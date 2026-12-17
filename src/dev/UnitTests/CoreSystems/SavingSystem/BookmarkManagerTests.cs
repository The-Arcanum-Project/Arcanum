#region

using Arcanum.Core.CoreSystems.ProjectFileUtil.Mod;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GameObjects.InGame.Map.LocationCollections;
using Arcanum.Core.GameObjects.InGame.Map.LocationCollections.SubObjects;

#endregion

namespace UnitTests.CoreSystems.SavingSystem;

[TestFixture]
public class BookmarkManagerTests
{
   private string _tempRoot = null!;
   private string _vanillaRoot = null!;
   private string _modRoot = null!;

   [SetUp]
   public void SetUp()
   {
      _tempRoot = Path.Combine(Path.GetTempPath(), "ArcanumBookmarkTests_" + Guid.NewGuid().ToString("N"));
      _vanillaRoot = Path.Combine(_tempRoot, "vanilla");
      _modRoot = Path.Combine(_tempRoot, "mod");
      Directory.CreateDirectory(_vanillaRoot);
      Directory.CreateDirectory(_modRoot);
   }

   [TearDown]
   public void TearDown()
   {
      if (Directory.Exists(_tempRoot))
         Directory.Delete(_tempRoot, true);
   }

   [Test]
   public void DiscoverBookmarks_ParsesBookmarksFileAndUnlistedSetupFolders_ExcludesTemplates()
   {
      var bookmarksDir = Path.Combine(_vanillaRoot, "main_menu", "common", "bookmarks");
      Directory.CreateDirectory(bookmarksDir);
      File.WriteAllText(Path.Combine(bookmarksDir, "00_bookmarks.txt"),
                        """
                        bookmark_1337 = {
                           start_date = 1337.4.1
                           end_date = 1836.12.31
                           setup_folder = "setup/1337"
                        }
                        """);

      CreateFile(_vanillaRoot, "main_menu", "setup", "1337", "02_core.txt", "");
      CreateFile(_vanillaRoot, "main_menu", "setup", "1658", "02_core.txt", """include = "setup/1337/02_core" """);
      CreateFile(_vanillaRoot, "main_menu", "setup", "templates", "catholic_monarchy.txt", "");

      var vanillaSpace = MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly);
      var modSpace = MakeSpace("Mod", _modRoot, DataSpace.AccessType.ReadWrite);

      var bookmarks = BookmarkManager.DiscoverBookmarks(vanillaSpace, [], modSpace);

      Assert.That(bookmarks.Count, Is.EqualTo(2));
      Assert.That(bookmarks[0].Key, Is.EqualTo("bookmark_1337"));
      Assert.That(bookmarks[0].SetupFolder, Is.EqualTo("setup/1337"));
      Assert.That(bookmarks[0].LocalPath, Is.EqualTo(new[] { "main_menu", "setup", "1337" }));
      Assert.That(bookmarks[0].StartDate, Is.EqualTo("1337.4.1"));
      Assert.That(bookmarks[0].IsDefinedInBookmarksFile, Is.True);

      Assert.That(bookmarks[1].Key, Is.EqualTo("1658"));
      Assert.That(bookmarks[1].SetupFolder, Is.EqualTo("setup/1658"));
      Assert.That(bookmarks[1].IsDefinedInBookmarksFile, Is.False);
   }

   [Test]
   public void DiscoverBookmarks_FallsBackToLegacyStartFolder_WhenNo14BookmarksExist()
   {
      CreateFile(_vanillaRoot, "main_menu", "setup", "start", "10_countries.txt", "");

      var vanillaSpace = MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly);
      var bookmarks = BookmarkManager.DiscoverBookmarks(vanillaSpace, [], DataSpace.Empty);

      Assert.That(bookmarks.Count, Is.EqualTo(1));
      Assert.That(bookmarks[0].SetupFolder, Is.EqualTo("setup/start"));
      Assert.That(bookmarks[0].LocalPath, Is.EqualTo(new[] { "main_menu", "setup", "start" }));
   }

   [Test]
   public void GetAllFilesForDirectory_ModOnlyBookmarkFolder_DoesNotThrowWhenMissingInVanilla()
   {
      CreateFile(_modRoot, "main_menu", "setup", "1444", "10_countries.txt", "");

      FileManager.DependentDataSpaces = [MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly)];
      FileManager.ModDataSpace = MakeSpace("Mod", _modRoot, DataSpace.AccessType.ReadWrite);

      var files = FileManager.GetAllFilesForDirectory(["main_menu", "setup", "1444"], "*.txt");

      Assert.That(files.Count, Is.EqualTo(1));
      Assert.That(files.First().Filename, Is.EqualTo("10_countries.txt"));
      Assert.That(files.First().DataSpace, Is.EqualTo(FileManager.ModDataSpace));
   }

   [Test]
   public void ResolveMainMenuRelativeFile_PrefersModOverVanilla()
   {
      CreateFile(_vanillaRoot, "main_menu", "setup", "1337", "02_core.txt", "# vanilla");
      CreateFile(_modRoot, "main_menu", "setup", "1337", "02_core.txt", "# mod");

      FileManager.DependentDataSpaces = [MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly)];
      FileManager.ModDataSpace = MakeSpace("Mod", _modRoot, DataSpace.AccessType.ReadWrite);

      var resolved = FileManager.ResolveMainMenuRelativeFile("setup/1337/02_core", FileDescriptor.Empty);

      Assert.That(resolved, Is.Not.Null);
      Assert.That(resolved!.Path.DataSpace, Is.EqualTo(FileManager.ModDataSpace));
      Assert.That(resolved.Path.Filename, Is.EqualTo("02_core.txt"));
   }

   [Test]
   public void ResetSetupProperties_ResetsSetupFields_PreservesBaseLocationAndCountryDefinition()
   {
      var loc = new Location
      {
         UniqueId = "stockholm",
         ColorIndex = 42,
         Prosperity = 0.75f,
      };
      var def = new CountryDefinition { UniqueId = "SWE" };
      var country = new Country("SWE")
      {
         Definition = def,
         Capital = loc,
         StartingTechLevel = 5,
      };
      country.OwnControlCores.Add(loc);

      loc.ResetSetupProperties();
      country.ResetSetupProperties();

      Assert.That(loc.ColorIndex, Is.EqualTo(42));
      Assert.That(loc.Prosperity, Is.EqualTo(0f));
      Assert.That(loc.Pops, Is.Empty);

      Assert.That(country.UniqueId, Is.EqualTo("SWE"));
      Assert.That(country.Definition, Is.SameAs(def));
      Assert.That(country.Capital, Is.EqualTo(Location.Empty));
      Assert.That(country.StartingTechLevel, Is.EqualTo(0));
      Assert.That(country.OwnControlCores, Is.Empty);
   }

   [Test]
   public void ResolveBookmark_MatchesByKeyFolderNameOrSetupFolder()
   {
      List<BookmarkInfo> bookmarks =
      [
         new("bookmark_1337", "setup/1337", "1337.4.1", "1836.12.31", true), new("1658", "setup/1658", isDefinedInBookmarksFile: false),
      ];

      Assert.That(BookmarkManager.ResolveBookmark(bookmarks, "bookmark_1337").SetupFolder, Is.EqualTo("setup/1337"));
      Assert.That(BookmarkManager.ResolveBookmark(bookmarks, "1658").SetupFolder, Is.EqualTo("setup/1658"));
      Assert.That(BookmarkManager.ResolveBookmark(bookmarks, "setup/1658").Key, Is.EqualTo("1658"));
      Assert.That(BookmarkManager.ResolveBookmark(bookmarks, null).Key, Is.EqualTo("bookmark_1337"));
   }

   [Test]
   public void ProjectFileDescriptorValidate_RejectsEmptyVanillaFolder_AcceptsRequiredFiles()
   {
      var vanillaSpace = MakeSpace("Vanilla", _vanillaRoot, DataSpace.AccessType.ReadOnly);
      var modSpace = MakeSpace("Mod", _modRoot, DataSpace.AccessType.ReadWrite);
      var desc = new ProjectFileDescriptor("EmptyMod", modSpace, vanillaSpace);

      Assert.That(desc.Validate(out var errors), Is.False);
      Assert.That(errors.Any(e => e.Contains("in_game/map_data/default.map")), Is.True);

      CreateFile(_vanillaRoot, "in_game", "map_data", "default.map", "");
      CreateFile(_vanillaRoot, "in_game", "map_data", "locations.png", "");
      CreateFile(_vanillaRoot, "in_game", "map_data", "definitions.txt", "");
      Directory.CreateDirectory(Path.Combine(_vanillaRoot, "in_game", "map_data", "named_locations"));
      Directory.CreateDirectory(Path.Combine(_vanillaRoot, "main_menu", "common", "named_colors"));
      CreateFile(_vanillaRoot, "main_menu", "setup", "1337", "02_core.txt", "");

      Assert.That(desc.Validate(out var validErrors), Is.True);
      Assert.That(validErrors, Is.Empty);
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