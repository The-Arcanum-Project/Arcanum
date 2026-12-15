#region

using Arcanum.Core.CoreSystems.History;
using Arcanum.Core.CoreSystems.Parsing.NodeParser.Parser;
using Arcanum.Core.CoreSystems.Parsing.ParsingMaster;
using Arcanum.Core.CoreSystems.Parsing.Steps.Setup;
using Arcanum.Core.CoreSystems.SavingSystem.AGS;
using Arcanum.Core.CoreSystems.SavingSystem.FileWatcher;

#endregion

namespace Arcanum.Core.CoreSystems.SavingSystem.Util;

/// <summary>
///    Discovers EU5 1.4+ bookmarks (from <c>main_menu/common/bookmarks</c> and <c>main_menu/setup/*</c>),
///    tracks the active bookmark, and orchestrates live bookmark switching in the editor.
/// </summary>
public static class BookmarkManager
{
   private static readonly HashSet<string> NonBookmarkSetupFolders = new(StringComparer.OrdinalIgnoreCase) { "templates" };

   private static List<BookmarkInfo> _availableBookmarks = [BookmarkInfo.Default];

   public static IReadOnlyList<BookmarkInfo> AvailableBookmarks => _availableBookmarks;

   public static BookmarkInfo ActiveBookmark { get; private set; } = BookmarkInfo.Default;

   public static string[] ActiveSetupLocalPath => ActiveBookmark.LocalPath;

   public static event Action<BookmarkInfo>? ActiveBookmarkChanged;

   public static event Action<IReadOnlyList<BookmarkInfo>>? AvailableBookmarksChanged;

   /// <summary>
   ///    Discovers all bookmarks across vanilla, dependent base mods, and the active mod.
   ///    Supports EU5 1.4+ (<c>main_menu/common/bookmarks/*.txt</c> + <c>main_menu/setup/&lt;folder&gt;</c>)
   ///    and falls back to the pre-1.4 flat <c>main_menu/setup/start</c> layout when no 1.4 bookmarks exist.
   /// </summary>
   public static List<BookmarkInfo> DiscoverBookmarks(DataSpace vanilla,
                                                      IEnumerable<DataSpace>? dependentMods,
                                                      DataSpace mod)
   {
      List<DataSpace> orderedSpaces = [];
      if (vanilla.IsValid)
         orderedSpaces.Add(vanilla);
      if (dependentMods != null)
         foreach (var dep in dependentMods)
            if (dep.IsValid && !orderedSpaces.Contains(dep))
               orderedSpaces.Add(dep);

      if (mod.IsValid && !orderedSpaces.Contains(mod))
         orderedSpaces.Add(mod);

      Dictionary<string, BookmarkInfo> definedByKey = new(StringComparer.OrdinalIgnoreCase);
      HashSet<string> seenSetupFolders = new(StringComparer.OrdinalIgnoreCase);

      // 1. Parse main_menu/common/bookmarks/*.txt in load order (vanilla -> base mods -> mod)
      foreach (var space in orderedSpaces)
      {
         var bookmarksDir = Path.Combine(space.FullPath, "main_menu", "common", "bookmarks");
         if (!Directory.Exists(bookmarksDir))
            continue;

         var files = Directory.GetFiles(bookmarksDir, "*.txt");
         Array.Sort(files, StringComparer.OrdinalIgnoreCase);

         foreach (var file in files)
            ParseBookmarksFile(file, definedByKey);
      }

      List<BookmarkInfo> results = [.. definedByKey.Values];
      foreach (var bm in results)
         seenSetupFolders.Add(bm.SetupFolder);

      // 2. Discover any additional bookmark folders under main_menu/setup/<name> (e.g. vanilla 1658 or custom folders)
      Dictionary<string, BookmarkInfo> unlistedByFolder = new(StringComparer.OrdinalIgnoreCase);
      foreach (var space in orderedSpaces)
      {
         var setupDir = Path.Combine(space.FullPath, "main_menu", "setup");
         if (!Directory.Exists(setupDir))
            continue;

         foreach (var dir in Directory.GetDirectories(setupDir))
         {
            var folderName = Path.GetFileName(dir);
            if (string.IsNullOrEmpty(folderName) || NonBookmarkSetupFolders.Contains(folderName))
               continue;

            var setupFolder = $"setup/{folderName}";
            if (seenSetupFolders.Contains(setupFolder))
               continue;

            // Only treat it as a bookmark folder if it actually contains .txt setup files
            if (Directory.GetFiles(dir, "*.txt").Length == 0)
               continue;

            if (!unlistedByFolder.ContainsKey(setupFolder))
               unlistedByFolder[setupFolder] = new(folderName, setupFolder, isDefinedInBookmarksFile: false);
         }
      }

      // If we found 1.4 bookmarks, ignore any leftover legacy "start" folder unless it's the only one.
      var hasNonLegacyBookmarks = results.Count > 0 ||
                                  unlistedByFolder.Keys.Any(f => !f.Equals(BookmarkInfo.LEGACY_SETUP_FOLDER,
                                                                           StringComparison.OrdinalIgnoreCase));

      foreach (var kv in unlistedByFolder.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
      {
         if (hasNonLegacyBookmarks &&
             kv.Key.Equals(BookmarkInfo.LEGACY_SETUP_FOLDER, StringComparison.OrdinalIgnoreCase))
            continue;

         results.Add(kv.Value);
      }

      if (results.Count == 0)
         results.Add(BookmarkInfo.Default);

      return results;
   }

   /// <summary>
   ///    Discovers bookmarks for the currently loaded <see cref = "FileManager" /> data spaces
   ///    and selects <paramref name = "preferredBookmark" /> if available.
   /// </summary>
   public static BookmarkInfo InitializeForCurrentProject(string? preferredBookmark = null)
   {
      var vanilla = FileManager.DependentDataSpaces.Length > 0 ? FileManager.VanillaDataSpace : DataSpace.Empty;
      var deps = FileManager.DependentDataSpaces.Length > 1 ? FileManager.DependentDataSpaces[1..] : [];
      var discovered = DiscoverBookmarks(vanilla, deps, FileManager.ModDataSpace);

      _availableBookmarks = discovered;
      AvailableBookmarksChanged?.Invoke(_availableBookmarks);

      var chosen = ResolveBookmark(discovered, preferredBookmark);
      SetActiveBookmark(chosen);
      return chosen;
   }

   public static BookmarkInfo ResolveBookmark(IReadOnlyList<BookmarkInfo> bookmarks, string? preferred)
   {
      if (bookmarks.Count == 0)
         return BookmarkInfo.Default;

      if (!string.IsNullOrWhiteSpace(preferred))
      {
         var match = bookmarks.FirstOrDefault(b => b.MatchesIdentifier(preferred));
         if (match != null)
            return match;
      }

      // Prefer default 1337 bookmark if present, otherwise first defined bookmark, otherwise first entry.
      return bookmarks.FirstOrDefault(b => b.MatchesIdentifier(BookmarkInfo.DEFAULT_BOOKMARK_KEY) ||
                                           b.MatchesIdentifier(BookmarkInfo.DEFAULT_SETUP_FOLDER)) ??
             bookmarks.FirstOrDefault(b => b.IsDefinedInBookmarksFile) ??
             bookmarks[0];
   }

   /// <summary>
   ///    Updates the active bookmark and re-points <see cref = "DescriptorDefinitions.MainMenuSetupParsingDescriptor" />.
   ///    Call before initial parsing or as part of <see cref = "SwitchBookmarkLive" />.
   /// </summary>
   public static void SetActiveBookmark(BookmarkInfo bookmark)
   {
      ArgumentNullException.ThrowIfNull(bookmark);
      ActiveBookmark = bookmark;
      DescriptorDefinitions.MainMenuSetupParsingDescriptor.SetLocalPath(bookmark.LocalPath);
      ActiveBookmarkChanged?.Invoke(bookmark);
   }

   /// <summary>
   ///    Switches the active bookmark live in an already-loaded Arcanum session without reloading
   ///    map data or common definitions. Unloads setup state, re-points the setup descriptor,
   ///    re-runs <see cref = "SetupParsingStep" />, and updates Queastor.
   /// </summary>
   public static bool SwitchBookmarkLive(BookmarkInfo targetBookmark)
   {
      ArgumentNullException.ThrowIfNull(targetBookmark);

      if (targetBookmark.Equals(ActiveBookmark))
         return true;

      var setupDescriptor = DescriptorDefinitions.MainMenuSetupParsingDescriptor;
      var setupService = setupDescriptor.LoadingService[0];

      // 1. Unregister file watchers for old bookmark files
      foreach (var oldFile in setupDescriptor.Files)
         FileStateManager.UnregisterPath(oldFile.Path);

      // 2. Clear dirty tracking and undo history (setup edits belong to the previous bookmark)
      CommandManager.FinalizeCurrentCommand();
      SaveMaster.ClearAllChanges();
      AppData.HistoryManager.Clear();

      // 3. Unload all setup-owned in-memory state (preserving map/common/definition base data)
      SetupParsingManager.UnloadAllSetupState();

      // 4. Switch active bookmark and reset descriptor file cache
      SetActiveBookmark(targetBookmark);

      // 5. Re-run SetupParsingStep for the new bookmark folder
      bool success;
      if (ParsingMaster.Instance.ParsingSteps > 0)
      {
         var parsingStep = setupService.GetParsingStep();
         success = parsingStep.Execute();
      }
      else
         success = LoadActiveBookmarkSetupFiles();

      // 6. Refresh Queastor search index with the newly loaded Characters & Dynasties
      SetupParsingManager.RefreshQueastorForSetupObjects();

      ArcLog.WriteLine("BKM",
                       success ? LogLevel.INF : LogLevel.ERR,
                       $"Live bookmark switch to '{targetBookmark.DisplayName}' ({targetBookmark.SetupFolder}) completed: success={success}");

      return success;
   }

   /// <summary>
   ///    Loads all setup files in the currently active bookmark folder directly via <see cref = "SetupParsingManager" />.
   /// </summary>
   public static bool LoadActiveBookmarkSetupFiles()
   {
      var setupDescriptor = DescriptorDefinitions.MainMenuSetupParsingDescriptor;
      var files = setupDescriptor.Files.OrderBy(f => f.Path.FullPath, StringComparer.OrdinalIgnoreCase).ToList();
      var allSucceeded = true;

      foreach (var file in files)
         if (!SetupParsingManager.LoadFile(file, null))
            allSucceeded = false;

      return allSucceeded;
   }

   private static void ParseBookmarksFile(string fullPath, Dictionary<string, BookmarkInfo> target)
   {
      string content;
      try
      {
         content = IO.IO.ReadAllTextUtf8(fullPath) ?? string.Empty;
      }
      catch (Exception ex)
      {
         ArcLog.WriteLine("BKM", LogLevel.WRN, $"Failed to read bookmarks file '{fullPath}': {ex.Message}");
         return;
      }

      if (string.IsNullOrWhiteSpace(content))
         return;

      RootNode root;
      try
      {
         var lexer = new Lexer(content);
         var parser = new Parser(lexer.ScanTokens());
         root = parser.Parse();
      }
      catch (Exception ex)
      {
         ArcLog.WriteLine("BKM", LogLevel.WRN, $"Failed to parse bookmarks file '{fullPath}': {ex.Message}");
         return;
      }

      var span = content.AsSpan();
      foreach (var statement in root.Statements)
      {
         if (statement is not BlockNode block)
            continue;

         var key = ExtractKey(block.KeyNode, span);
         if (string.IsNullOrWhiteSpace(key))
            continue;

         string? startDate = null;
         string? endDate = null;
         string? setupFolder = null;

         foreach (var child in block.Children)
         {
            if (child is not ContentNode cn)
               continue;

            var propKey = ExtractKey(cn.KeyNode, span);
            var propVal = ExtractLiteral(cn.Value, span);
            if (propKey == null || propVal == null)
               continue;

            if (propKey.Equals("start_date", StringComparison.OrdinalIgnoreCase))
               startDate = propVal;
            else if (propKey.Equals("end_date", StringComparison.OrdinalIgnoreCase))
               endDate = propVal;
            else if (propKey.Equals("setup_folder", StringComparison.OrdinalIgnoreCase))
               setupFolder = propVal;
         }

         if (string.IsNullOrWhiteSpace(setupFolder))
            continue;

         target[key] = new(key, setupFolder, startDate, endDate, true);
      }
   }

   private static string? ExtractKey(KeyNodeBase keyNode, ReadOnlySpan<char> source)
   {
      if (keyNode is SimpleKeyNode skn)
         return source.Slice(skn.KeyToken.Start, skn.KeyToken.Length).ToString().Trim('"');

      return null;
   }

   private static string? ExtractLiteral(ValueNode valueNode, ReadOnlySpan<char> source)
   {
      if (valueNode is LiteralValueNode lvn)
         return source.Slice(lvn.Value.Start, lvn.Value.Length).ToString().Trim('"');

      return null;
   }
}