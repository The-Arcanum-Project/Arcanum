#region

using Arcanum.Core.CoreSystems.Parsing.NodeParser.NodeHelpers;
using Arcanum.Core.CoreSystems.Parsing.NodeParser.Parser;
using Arcanum.Core.CoreSystems.Parsing.NodeParser.ToolBox;
using Arcanum.Core.CoreSystems.Parsing.ParsingMaster;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GameObjects.BaseTypes;
using Arcanum.Core.GameObjects.InGame.Map.LocationCollections;
using Arcanum.Core.Utils.Sorting;
using Area = Arcanum.Core.GameObjects.InGame.Map.LocationCollections.Area;
using Continent = Arcanum.Core.GameObjects.InGame.Map.LocationCollections.Continent;
using Province = Arcanum.Core.GameObjects.InGame.Map.LocationCollections.Province;
using Region = Arcanum.Core.GameObjects.InGame.Map.LocationCollections.Region;

#endregion

namespace Arcanum.Core.CoreSystems.Parsing.Steps.InGame.Map;

[ParserFor(typeof(Continent))]
public partial class DefinitionsParsing(IEnumerable<IDependencyNode<string>> dependencies)
   : ParserValidationLoadingService<Continent>(dependencies)
{
   public override List<Type> ParsedObjects => [typeof(Continent), typeof(SubContinent), typeof(Region), typeof(Area), typeof(Province)];

   public override bool UnloadSingleFileContent(Eu5FileObj fileObj, FileDescriptor descriptor, object? lockObject)
   {
      Globals.Continents.Clear();
      Globals.SubContinents.Clear();
      Globals.Regions.Clear();
      Globals.Areas.Clear();
      Globals.Provinces.Clear();
      return true;
   }

   public override bool AfterLoadingStep(FileDescriptor descriptor)
   {
      var provinces = Globals.Provinces.Values.OrderBy(x => x.FileLocation.CharPos).ToList();
      for (var i = 0; i < provinces.Count; i++)
      {
         var province = provinces[i];
         province.Index = i;
      }

      var areas = Globals.Areas.Values.OrderBy(x => x.FileLocation.CharPos).ToList();
      for (var i = 0; i < areas.Count; i++)
      {
         var area = areas[i];
         area.Index = i;
      }

      var regions = Globals.Regions.Values.OrderBy(x => x.FileLocation.CharPos).ToList();
      for (var i = 0; i < regions.Count; i++)
      {
         var region = regions[i];
         region.Index = i;
      }

      var superRegions = Globals.SubContinents.Values.OrderBy(x => x.FileLocation.CharPos).ToList();
      for (var i = 0; i < superRegions.Count; i++)
      {
         var superRegion = superRegions[i];
         superRegion.Index = i;
      }

      var continents = Globals.Continents.Values.OrderBy(x => x.FileLocation.CharPos).ToList();
      for (var i = 0; i < continents.Count; i++)
      {
         var continent = continents[i];
         continent.Index = i;
      }

      return true;
   }

   public override void LoadSingleFile(RootNode rn,
                                       ref ParsingContext pc,
                                       Eu5FileObj fileObj,
                                       object? lockObject)
   {
      var continentGlobals = Continent.GetGlobalItems();
      var superRegionGlobals = SubContinent.GetGlobalItems();
      var regionGlobals = Region.GetGlobalItems();
      var areaGlobals = Area.GetGlobalItems();
      var provinceGlobals = Province.GetGlobalItems();

      CommentNode? lastContinentComment = null;
      foreach (var sn in rn.Statements)
      {
         if (sn is CommentNode comNode)
         {
            lastContinentComment = comNode;
            continue;
         }

         // Continent level locations
         if (!sn.IsBlockNode(ref pc, out var contBn))
            continue;

         var continentKey = pc.SliceString(contBn);
         var continent = IEu5Object<Continent>.CreateInstance(continentKey, fileObj);
         if (!contBn.KeyNode.IsSimpleKeyNode(ref pc, out var contKeyNode))
            continue;

         if (lastContinentComment is not null)
         {
            continent.AddStandaloneComment(lastContinentComment.CommentText);
            lastContinentComment = null;
         }

         continent.FileLocation = contBn.GetFileLocation();

         LUtil.TryAddToGlobals(contKeyNode.KeyToken,
                               ref pc,
                               continent,
                               continentGlobals);

         CommentNode? superReiognComment = null;
         foreach (var superRegionSn in contBn.Children)
         {
            if (superRegionSn is CommentNode sComNode)
            {
               superReiognComment = sComNode;
               continue;
            }

            // SuperRegion level locations
            if (!superRegionSn.IsBlockNode(ref pc, out var srBn))
               continue;

            var superRegionKey = pc.SliceString(srBn);
            var superRegion = IEu5Object<SubContinent>.CreateInstance(superRegionKey, fileObj);
            if (!srBn.KeyNode.IsSimpleKeyNode(ref pc, out var srKeyNode))
               continue;

            if (superReiognComment is not null)
            {
               superRegion.AddStandaloneComment(superReiognComment.CommentText);
               superReiognComment = null;
            }

            superRegion.FileLocation = srBn.GetFileLocation();

            LUtil.TryAddToGlobals(srKeyNode.KeyToken,
                                  ref pc,
                                  superRegion,
                                  superRegionGlobals);
            continent.SuperRegions.Add(superRegion);

            CommentNode? regionComment = null;
            foreach (var regionSn in srBn.Children)
            {
               if (regionSn is CommentNode rComNode)
               {
                  regionComment = rComNode;
                  continue;
               }

               // Region level locations
               if (!regionSn.IsBlockNode(ref pc, out var rBn))
                  continue;

               var regionKey = pc.SliceString(rBn);
               var region = IEu5Object<Region>.CreateInstance(regionKey, fileObj);
               if (!rBn.KeyNode.IsSimpleKeyNode(ref pc, out var rKeyNode))
                  continue;

               if (regionComment is not null)
               {
                  region.AddStandaloneComment(regionComment.CommentText);
                  regionComment = null;
               }

               region.FileLocation = rBn.GetFileLocation();

               LUtil.TryAddToGlobals(rKeyNode.KeyToken, ref pc, region, regionGlobals);
               superRegion.Regions.Add(region);

               CommentNode? areaComment = null;
               foreach (var areaSn in rBn.Children)
               {
                  if (areaSn is CommentNode aComNode)
                  {
                     areaComment = aComNode;
                     continue;
                  }

                  // Area level locations
                  if (!areaSn.IsBlockNode(ref pc, out var aBn))
                     continue;

                  var areaKey = pc.SliceString(aBn);
                  var area = IEu5Object<Area>.CreateInstance(areaKey, fileObj);
                  if (!aBn.KeyNode.IsSimpleKeyNode(ref pc, out var aKeyNode))
                     continue;

                  if (areaComment is not null)
                  {
                     area.AddStandaloneComment(areaComment.CommentText);
                     areaComment = null;
                  }

                  area.FileLocation = aBn.GetFileLocation();

                  LUtil.TryAddToGlobals(aKeyNode.KeyToken, ref pc, area, areaGlobals);
                  region.Areas.Add(area);

                  CommentNode? provinceComment = null;
                  foreach (var provinceSn in aBn.Children)
                  {
                     if (provinceSn is CommentNode pComNode)
                     {
                        provinceComment = pComNode;
                        continue;
                     }

                     // Province level locations
                     if (!provinceSn.IsBlockNode(ref pc, out var pBn))
                        continue;

                     var provinceKey = pc.SliceString(pBn);
                     var province = IEu5Object<Province>.CreateInstance(provinceKey, fileObj);
                     if (!pBn.KeyNode.IsSimpleKeyNode(ref pc, out var pKeyNode))
                        continue;

                     if (provinceComment is not null)
                     {
                        province.AddStandaloneComment(provinceComment.CommentText);
                        provinceComment = null;
                     }

                     province.FileLocation = pBn.GetFileLocation();

                     LUtil.TryAddToGlobals(pKeyNode.KeyToken,
                                           ref pc,
                                           province,
                                           provinceGlobals);
                     area.Provinces.Add(province);

                     foreach (var locationSn in pBn.Children)
                     {
                        // Actual locations
                        if (!locationSn.IsKeyOnlyNode(ref pc, out var kNode))
                           continue;

                        if (!LUtil.ParseLocation(kNode, ref pc, out var location))
                           continue;

                        province.Locations.Add(location);
                     }
                  }
               }
            }
         }
      }
   }

   protected override void ParsePropertiesToObject(BlockNode block,
                                                   Continent target,
                                                   ref ParsingContext pc,
                                                   bool allowUnknownNodes)
      //TODO implement reloading of the definitions without destroying any references
      => throw new NotSupportedException("DefinitionsParsing should only be used in loading phase.");
}