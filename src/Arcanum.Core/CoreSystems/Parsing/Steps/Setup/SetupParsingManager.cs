#region

using System.Collections.Frozen;
using System.Diagnostics;
using Arcanum.Core.CoreSystems.ErrorSystem.BaseErrorTypes;
using Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.Helpers;
using Arcanum.Core.CoreSystems.Parsing.NodeParser.NodeHelpers;
using Arcanum.Core.CoreSystems.Parsing.NodeParser.Parser;
using Arcanum.Core.CoreSystems.Parsing.ParsingMaster;
using Arcanum.Core.CoreSystems.Parsing.Steps.MainMenu.Setup;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.AGS;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GameObjects.BaseTypes;
using Arcanum.Core.GameObjects.InGame.AbstractMechanics;
using Arcanum.Core.GameObjects.InGame.Court;
using Arcanum.Core.Registry;

#endregion

namespace Arcanum.Core.CoreSystems.Parsing.Steps.Setup;
/*
 * To interpret *any* file in the /main_menu/setup/start directory we have to parse them into blocks
 * Then depending on the block key or the content key we categorize them to invoke their specific interpreters
 */

/// <summary>
/// Always called last during loading as this has a shit ton of dependencies but nothing depends on this.
/// </summary>
public static class SetupParsingManager
{
   private static readonly FrozenDictionary<string, SetupFileLoadingService> SetupFileLoaders;

   // Each file which edits the given object will be listed here if it originates from the setup folder.
   private static readonly Dictionary<Type, List<Eu5FileObj>> PartDefinitions = [];

   public static Type[] ParsedTypes
   {
      get
      {
         if (field == null)
         {
            List<Type> types = [];
            foreach (var service in RegisteredServices)
               types.AddRange(service.ParsedObjects);
            field = [.. types];
         }

         return field;
      }
   }

   public static List<SetupFileLoadingService> RegisteredServices => SetupFileLoaders.Values.ToList();

   static SetupParsingManager()
   {
      // All dependencies can be empty here as this is enforced to be last.
      SetupFileLoaders = new Dictionary<string, SetupFileLoadingService>
      {
         { "dynasty_manager", new DynastyManagerParsing([]) },
         { "locations", new LocationSetupParsing([]) },
         { "building_manager", new BuildingManagerParsing([]) },
         { "character_db", new CharacterParsing([]) },
         { "countries", new CountryParsing([]) },
         { "current_age", new CurrentAgeParsing([]) },
      }.ToFrozenDictionary();
   }

   public static Eu5FileObj[] LoadedFiles
   {
      get
      {
         HashSet<Eu5FileObj> objs = [];
         foreach (var subList in PartDefinitions.Values)
            objs.UnionWith(subList);
         return objs.ToArray();
      }
   }

   public static bool IsSetupObject(IEu5Object obj) => PartDefinitions.ContainsKey(obj.GetType());

   public static Type[] NestedSubTypes(IEu5Object eu5Obj)
   {
      List<Type> types = [eu5Obj.GetType()];
      foreach (var prop in eu5Obj.GetAllProperties())
      {
         object value;
         PropertySavingMetadata? first = null;
         Type? toAdd;

         if (eu5Obj.IsCollection(prop))
         {
            toAdd = eu5Obj.GetNxItemType(prop);
            if (!EmptyRegistry.TryGet(toAdd, out value))
               continue;
         }
         else
         {
            toAdd = eu5Obj.GetNxPropType(prop);
            if (typeof(IEu5Object).IsAssignableFrom(toAdd))
               value = eu5Obj._getValue(prop);
            else
               continue;
         }

         Debug.Assert(value != null);
         Debug.Assert(toAdd != null);
         foreach (var p in eu5Obj.SaveableProps)
         {
            if (Equals(p.NxProp, prop))
            {
               first = p;
               break;
            }
         }

         if (value is IEu5Object && first?.ValueType != SavingValueType.Identifier && first?.CollectionAsPureIdentifierList == false)
            types.Add(toAdd);
      }

      return types.ToArray();
   }

   public static Type[] GetSetupTypesToProcess(List<IEu5Object> objects)
   {
      HashSet<Type> typesToProcess = [];
      for (var i = objects.Count - 1; i >= 0; i--)
      {
         var obj = objects[i];
         if (SaveMaster.SetupFileWritersByType.ContainsKey(obj.GetType()))
         {
            typesToProcess.Add(obj.GetType());
            objects.RemoveAt(i);
         }
      }

      HashSet<Eu5FileObj> files = [];
      HashSet<Type> processedTypes = [];

      foreach (var et in typesToProcess)
      {
         var (etFiles, etTypes) = GetAllFilesToOverwrite(et);
         files.UnionWith(etFiles);
         processedTypes.UnionWith(etTypes);
      }

      if (files.Count == 0 || processedTypes.Count == 0)
         return [];

      Debug.Assert(files.Count > 0, "There should be at least one file to process.");
      Debug.Assert(processedTypes.Count > 0, "There should be at least one type processed.");

      return [.. processedTypes];
   }

   public static (List<Eu5FileObj> files, List<Type> types) GetAllFilesToOverwrite(Type editedType)
   {
      Debug.Assert(PartDefinitions.ContainsKey(editedType), "Type must be a setup edited type.");

      Dictionary<Eu5FileObj, List<Type>> invertedParts = [];

      foreach (var (type, file) in PartDefinitions)
         foreach (var fo in file)
            if (!invertedParts.TryAdd(fo, [type]))
               invertedParts[fo].Add(type);

      var filesToProcess = new Queue<Eu5FileObj>(PartDefinitions[editedType]);
      List<Eu5FileObj> files = [];
      List<Type> processedTypes = [editedType];

      while (filesToProcess.Count > 0)
      {
         var currentFile = filesToProcess.Dequeue();
         if (files.Contains(currentFile))
            continue;

         files.Add(currentFile);

         if (!invertedParts.TryGetValue(currentFile, out var typesInFile))
            continue;

         foreach (var type in typesInFile)
         {
            if (processedTypes.Contains(type))
               continue;

            processedTypes.Add(type);
            if (!PartDefinitions.TryGetValue(type, out var relatedFiles))
               continue;

            foreach (var relatedFile in relatedFiles)
               if (!filesToProcess.Contains(relatedFile))
                  filesToProcess.Enqueue(relatedFile);
         }
      }

      Debug.Assert(files.Count > 0, "There should be at least one file to process.");
      Debug.Assert(processedTypes.Count > 0, "There should be at least one type processed.");

      Debug.Assert(files.Count == files.Distinct().Count(), "Files to process should be distinct.");
      Debug.Assert(processedTypes.Count == processedTypes.Distinct().Count(), "Processed types should be distinct.");

      return (files, processedTypes);
   }

   public static void Reset()
   {
      PartDefinitions.Clear();
   }

   /// <summary>
   ///    Unloads all setup-owned in-memory game state so a different bookmark's setup folder
   ///    can be loaded live without reloading map data or common definitions.
   /// </summary>
   public static void UnloadAllSetupState()
   {
      var queastor = Queastor.Queastor.GlobalInstance;

      foreach (var character in Globals.Characters.Values)
         RemoveFromQueastor(queastor, character);
      foreach (var dynasty in Globals.Dynasties.Values)
         RemoveFromQueastor(queastor, dynasty);

      Globals.Characters.Clear();
      Globals.Dynasties.Clear();
      Globals.Markets.Clear();
      Globals.Roads.Clear();

      foreach (var location in Globals.Locations.Values)
         location.ResetSetupProperties();

      foreach (var country in Globals.Countries.Values)
         country.ResetSetupProperties();

      Globals.BuildingsManager = new();
      Globals.SetupContentNodes.CurrentAge = Age.Empty;
      Globals.State = new();

      PartDefinitions.Clear();
   }

   /// <summary>
   ///    Re-indexes setup-created searchable objects (<see cref = "Character" /> and <see cref = "Dynasty" />)
   ///    into <see cref = "Queastor.Queastor.GlobalInstance" /> after a live bookmark reload.
   /// </summary>
   public static void RefreshQueastorForSetupObjects()
   {
      var queastor = Queastor.Queastor.GlobalInstance;
      Queastor.Queastor.AddIEu5ObjectsToQueastor(queastor, [typeof(Character), typeof(Dynasty)]);
      queastor.RebuildBkTreeFromIndex();
   }

   private static void RemoveFromQueastor(Queastor.Queastor queastor, IEu5Object eu5Obj)
   {
      queastor.RemoveFromIndex(eu5Obj);
      var uid = eu5Obj.UniqueId;
      if (string.IsNullOrWhiteSpace(uid))
         return;

      var start = 0;
      int next;
      while ((next = uid.IndexOf('_', start)) != -1)
      {
         queastor.RemoveFromIndex(eu5Obj, uid.Substring(start, next - start));
         start = next + 1;
      }

      if (start < uid.Length)
         queastor.RemoveFromIndex(eu5Obj, uid[start..]);
   }

   public static bool LoadFile(Eu5FileObj fo, object? lockObject)
   {
      HashSet<string> activeIncludes = new(StringComparer.OrdinalIgnoreCase);
      return LoadFileInternal(fo, lockObject, activeIncludes);
   }

   private static bool LoadFileInternal(Eu5FileObj fo, object? lockObject, HashSet<string> activeIncludes)
   {
      var normalizedFullPath = Path.GetFullPath(fo.Path.FullPath);
      if (!activeIncludes.Add(normalizedFullPath))
      {
         ArcLog.WriteLine("SPS", LogLevel.WRN, $"Skipping cyclic setup include: {fo.Path.FullPath}");
         return true;
      }

      try
      {
         ArcLog.WriteLine("SPS", LogLevel.INF, $"Loading setup file: {fo.Path.FullPath}");
         var rn = Parser.Parse(fo, out var source, out var ctx);
         var validation = true;
         var pc = new ParsingContext(ctx, source.AsSpan(), nameof(SetupParsingManager), ref validation);

         foreach (var sn in rn.Statements)
            if (sn is ContentNode or BlockNode)
            {
               var key = pc.SliceString(sn);

               // EU5 1.4 bookmark setup files can include another bookmark's file:
               // e.g. include = "setup/1337/02_core"
               if (sn is ContentNode includeCn && key.Equals("include", StringComparison.OrdinalIgnoreCase))
               {
                  if (!HandleSetupInclude(includeCn, ref pc, fo, lockObject, activeIncludes))
                     validation = false;
                  continue;
               }

               if (!SetupFileLoaders.TryGetValue(key, out var service))
               {
                  pc.SetContext(sn);
                  De.Warning(ref pc,
                             ParsingError.Instance.InvalidContentKeyOrType,
                             key,
                             SetupFileLoaders.Keys.ToArray());
                  pc.Fail();
                  continue;
               }

               ArcLog.WriteLine("SPS", LogLevel.INF, $"Loading setup file: {fo.Path.FullPath} with service for key: {key}");
               service.LoadSetupFile(sn, ref pc, fo, lockObject);
               foreach (var tt in service.ParsedObjects)
                  if (!PartDefinitions.TryAdd(tt, [fo]))
                     PartDefinitions[tt].Add(fo);
            }
            else if (sn is CommentNode)
            {
               continue;
            }
            else
            {
               pc.SetContext(sn);
               De.Warning(ref pc,
                          ParsingError.Instance.InvalidNodeType,
                          sn.GetType(),
                          new[] { typeof(ContentNode), typeof(BlockNode) },
                          pc.SliceString(sn));
               pc.Fail();
            }

         return validation;
      }
      finally
      {
         activeIncludes.Remove(normalizedFullPath);
      }
   }

   private static bool HandleSetupInclude(ContentNode includeCn,
                                          ref ParsingContext pc,
                                          Eu5FileObj currentFile,
                                          object? lockObject,
                                          HashSet<string> activeIncludes)
   {
      if (!includeCn.Value.IsLiteralValueNode(ref pc, out var lvn))
      {
         pc.Fail();
         return false;
      }

      var rawIncludePath = pc.SliceString(lvn).Trim('"');
      var includedFile = FileManager.ResolveMainMenuRelativeFile(rawIncludePath, currentFile.Descriptor);
      if (includedFile == null)
      {
         ArcLog.WriteLine("SPS",
                          LogLevel.WRN,
                          $"Could not resolve setup include '{rawIncludePath}' referenced from '{currentFile.Path.FullPath}'.");
         pc.Fail();
         return false;
      }

      return LoadFileInternal(includedFile, lockObject, activeIncludes);
   }

   public static void ReloadFileByService<T>(Eu5FileObj fileObj,
                                             object? lockObject)
   {
      SetupFileLoadingService service = null!;

      foreach (var s in SetupFileLoaders.Values)
         if (s.ParsedObjects.Contains(typeof(T)))
         {
            service = s;
            break;
         }

      if (service == null)
         throw new InvalidOperationException($"No setup file loader found for type {typeof(T).FullName}.");

      service.UnloadSingleFileContent(fileObj, null);
      LoadFile(fileObj, lockObject);
   }
}