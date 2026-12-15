#region

using System.Text;
using Arcanum.Core.CoreSystems.History;
using Arcanum.Core.CoreSystems.Nexus;
using Arcanum.Core.CoreSystems.Parsing.Steps.Setup;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.AGS;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.FlowControlServices;
using Arcanum.Core.GameObjects.InGame.Map.LocationCollections;
using Arcanum.Core.GlobalStates;

#endregion

namespace UnitTests.CoreSystems.SavingSystem;

[TestFixture]
public class BookmarkSaveLoadTests
{
   private string _tempRoot = null!;
   private string _vanillaRoot = null!;
   private string _modRoot = null!;
   private bool _previousCompactSetupFolder;

   [OneTimeSetUp]
   public void OneTimeSetUp()
   {
      Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
      EmptyValidation.ValidateEmptyObjects();
   }

   [SetUp]
   public void SetUp()
   {
      _previousCompactSetupFolder = Config.Settings.SavingConfig.CompactSetupFolder;
      Config.Settings.SavingConfig.CompactSetupFolder = false;

      _tempRoot = Path.Combine(Path.GetTempPath(), "ArcanumBookmarkSaveLoad_" + Guid.NewGuid().ToString("N"));
      _vanillaRoot = Path.Combine(_tempRoot, "vanilla");
      _modRoot = Path.Combine(_tempRoot, "mod");
      Directory.CreateDirectory(_vanillaRoot);
      Directory.CreateDirectory(_modRoot);

      // Set up minimal bookmarks + 1337 & 1658 setup files
      CreateFile(_vanillaRoot,
                 "main_menu",
                 "common",
                 "bookmarks",
                 "00_bookmarks.txt",
                 """
                 bookmark_1337 = {
                    start_date = 1337.4.1
                    end_date = 1836.12.31
                    setup_folder = "setup/1337"
                 }
                 bookmark_1658 = {
                    start_date = 1658.1.1
                    end_date = 1836.12.31
                    setup_folder = "setup/1658"
                 }
                 """);

      CreateFile(_vanillaRoot,
                 "main_menu",
                 "setup",
                 "1337",
                 "10_countries.txt",
                 """
                 countries = {
                    countries = {
                       SWE = {
                          starting_technology_level = 2
                          country_name = "SWEDEN_1337"
                          own_control_core = {
                             stockholm
                          }
                       }
                    }
                 }
                 """);

      CreateFile(_vanillaRoot,
                 "main_menu",
                 "setup",
                 "1658",
                 "10_countries.txt",
                 """
                 include = "setup/1337/10_countries"

                 countries = {
                    countries = {
                       SWE = {
                          starting_technology_level = 6
                          country_name = "SWEDEN_1658"
                          own_control_core = {
                             helsingborg
                          }
                       }
                    }
                 }
                 """);

      // Populate base non-setup Globals (locations & country shell)
      Globals.Locations["stockholm"] = new() { UniqueId = "stockholm", ColorIndex = 1 };
      Globals.Locations["helsingborg"] = new() { UniqueId = "helsingborg", ColorIndex = 2 };
      Globals.Countries["SWE"] = new("SWE") { Definition = new() { UniqueId = "SWE" } };

      FileManager.DependentDataSpaces = [MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly)];
      FileManager.ModDataSpace = MakeSpace("Mod", _modRoot, DataSpace.AccessType.ReadWrite);

      CommandManager.FinalizeCurrentCommand();
      SaveMaster.ClearAllChanges();
      AppData.HistoryManager.Clear();
      SetupParsingManager.Reset();
   }

   [TearDown]
   public void TearDown()
   {
      CommandManager.FinalizeCurrentCommand();
      SaveMaster.ClearAllChanges();
      AppData.HistoryManager.Clear();
      SetupParsingManager.UnloadAllSetupState();

      Globals.Locations.Remove("stockholm");
      Globals.Locations.Remove("helsingborg");
      Globals.Countries.Remove("SWE");

      Config.Settings.SavingConfig.CompactSetupFolder = _previousCompactSetupFolder;

      if (Directory.Exists(_tempRoot))
         Directory.Delete(_tempRoot, true);
   }

   [Test]
   public void NxSet_UndoRedo_RevertsAndReappliesSetupChanges_AndTracksDirtyState()
   {
      BookmarkManager.InitializeForCurrentProject("bookmark_1337");
      Assert.That(BookmarkManager.LoadActiveBookmarkSetupFiles(), Is.True);

      var swe = Globals.Countries["SWE"];
      var helsingborg = Globals.Locations["helsingborg"];

      Assert.That(swe.StartingTechLevel, Is.EqualTo(2));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337"));
      Assert.That(swe.OwnControlCores, Has.Count.EqualTo(1));
      Assert.That(AppData.HistoryManager.CanUndo, Is.False);
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.EqualTo(0));

      // Edit via Nx.Set and Nx.AddToCollection (recorded in HistoryManager + SaveMaster)
      Nx.Set(swe, Country.Field.StartingTechLevel, 5);
      CommandManager.FinalizeCurrentCommand();
      Nx.Set(swe, Country.Field.CountryName, "SWEDEN_EDITED");
      CommandManager.FinalizeCurrentCommand();
      Nx.AddToCollection(swe, Country.Field.OwnControlCores, helsingborg);
      CommandManager.FinalizeCurrentCommand();

      Assert.That(swe.StartingTechLevel, Is.EqualTo(5));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_EDITED"));
      Assert.That(swe.OwnControlCores, Has.Count.EqualTo(2));
      Assert.That(AppData.HistoryManager.CanUndo, Is.True);
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.GreaterThan(0));

      // Ctrl+Z (Undo) 3 times
      AppData.HistoryManager.Undo(false);
      Assert.That(swe.OwnControlCores, Has.Count.EqualTo(1));

      AppData.HistoryManager.Undo(false);
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337"));

      AppData.HistoryManager.Undo(false);
      Assert.That(swe.StartingTechLevel, Is.EqualTo(2));
      Assert.That(AppData.HistoryManager.CanUndo, Is.False);
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.EqualTo(0));

      // Ctrl+Y (Redo) 3 times
      Assert.That(AppData.HistoryManager.CanRedo, Is.True);
      AppData.HistoryManager.Redo(false);
      AppData.HistoryManager.Redo(false);
      AppData.HistoryManager.Redo(false);

      Assert.That(swe.StartingTechLevel, Is.EqualTo(5));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_EDITED"));
      Assert.That(swe.OwnControlCores, Has.Count.EqualTo(2));
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.GreaterThan(0));
   }

   [Test]
   public void SaveAndLoadAcrossBookmarks_PreservesPerBookmarkEdits_AndSupportsIncludes()
   {
      var bm1337 = BookmarkManager.InitializeForCurrentProject("bookmark_1337");
      var bm1658 = BookmarkManager.ResolveBookmark(BookmarkManager.AvailableBookmarks, "bookmark_1658");

      Assert.That(bm1337.SetupFolder, Is.EqualTo("setup/1337"));
      Assert.That(bm1658.SetupFolder, Is.EqualTo("setup/1658"));

      // 1. Load 1337
      Assert.That(BookmarkManager.LoadActiveBookmarkSetupFiles(), Is.True);
      var swe = Globals.Countries["SWE"];
      Assert.That(swe.StartingTechLevel, Is.EqualTo(2));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337"));
      Assert.That(swe.OwnControlCores.Select(l => l.UniqueId), Is.EquivalentTo(new[] { "stockholm" }));

      // 2. Edit 1337 via Nx.Set, verify undo/redo, then save to mod/main_menu/setup/1337/10_countries.txt
      Nx.Set(swe, Country.Field.StartingTechLevel, 3);
      CommandManager.FinalizeCurrentCommand();
      Nx.Set(swe, Country.Field.CountryName, "SWEDEN_1337_MOD");
      CommandManager.FinalizeCurrentCommand();

      AppData.HistoryManager.Undo(false);
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337"));
      AppData.HistoryManager.Redo(false);
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337_MOD"));

      SaveMaster.SaveAll(_ => { });

      var mod1337Countries = Path.Combine(_modRoot, "main_menu", "setup", "1337", "10_countries.txt");
      var mod1658Countries = Path.Combine(_modRoot, "main_menu", "setup", "1658", "10_countries.txt");
      Assert.That(File.Exists(mod1337Countries), Is.True);
      Assert.That(File.Exists(mod1658Countries), Is.False);
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.EqualTo(0));

      // 3. Switch live to 1658 (inherits 1337 via include + applies 1658 overrides)
      Assert.That(BookmarkManager.SwitchBookmarkLive(bm1658), Is.True);
      Assert.That(AppData.HistoryManager.CanUndo, Is.False);
      Assert.That(swe.StartingTechLevel, Is.EqualTo(6));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1658"));
      Assert.That(swe.OwnControlCores.Select(l => l.UniqueId), Is.EquivalentTo(new[] { "stockholm", "helsingborg" }));

      // 4. Edit 1658 via Nx.Set and save to mod/main_menu/setup/1658/10_countries.txt
      Nx.Set(swe, Country.Field.StartingTechLevel, 9);
      CommandManager.FinalizeCurrentCommand();
      SaveMaster.SaveAll(_ => { });

      Assert.That(File.Exists(mod1658Countries), Is.True);
      Assert.That(SaveMaster.GetNeedsToBeSaveCount, Is.EqualTo(0));

      // 5. Switch live back to 1337 -> verify our saved 1337 edits reload cleanly without 1658 bleed-over
      Assert.That(BookmarkManager.SwitchBookmarkLive(bm1337), Is.True);
      Assert.That(swe.StartingTechLevel, Is.EqualTo(3));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1337_MOD"));
      Assert.That(swe.OwnControlCores.Select(l => l.UniqueId), Is.EquivalentTo(new[] { "stockholm" }));

      // 6. Switch live back to 1658 -> verify our saved 1658 edits reload cleanly
      Assert.That(BookmarkManager.SwitchBookmarkLive(bm1658), Is.True);
      Assert.That(swe.StartingTechLevel, Is.EqualTo(9));
      Assert.That(swe.CountryName, Is.EqualTo("SWEDEN_1658"));
      Assert.That(swe.OwnControlCores.Select(l => l.UniqueId), Is.EquivalentTo(new[] { "stockholm", "helsingborg" }));
   }

   private static void CreateFile(string root, params string[] parts)
   {
      var content = parts[^1];
      var pathParts = parts[..^1];
      var fullPath = Path.Combine([root, .. pathParts]);
      Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
      File.WriteAllText(fullPath, content);
   }

   private static DataSpace MakeSpace(string name, string path, DataSpace.AccessType access) => new(name, path.Split(Path.DirectorySeparatorChar), access);
}