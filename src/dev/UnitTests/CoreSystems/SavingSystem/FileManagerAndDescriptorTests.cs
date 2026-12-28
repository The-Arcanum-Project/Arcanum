using Arcanum.Core.CoreSystems.Parsing.DocumentsLoading;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GlobalStates;

namespace UnitTests.CoreSystems.SavingSystem;

[TestFixture]
public class FileManagerAndDescriptorTests
{
   private ModMetadata? _originalMetadata;
   private DataSpace _originalModDataSpace = DataSpace.Empty;
   private string _tempRoot = string.Empty;

   [SetUp]
   public void SetUp()
   {
      _originalMetadata = CoreData.ModMetadata;
      _originalModDataSpace = FileManager.ModDataSpace;
      _tempRoot = Path.Combine(Path.GetTempPath(), $"ArcanumTests_{Guid.NewGuid():N}");
      Directory.CreateDirectory(_tempRoot);
   }

   [TearDown]
   public void TearDown()
   {
      CoreData.ModMetadata = _originalMetadata!;
      FileManager.ModDataSpace = _originalModDataSpace;
      if (Directory.Exists(_tempRoot))
         Directory.Delete(_tempRoot, true);
   }

   [Test]
   public void IsPathReplaced_MatchesExactDirectoryPath()
   {
      CoreData.ModMetadata = new("TestMod") { ReplacePaths = ["in_game/common/languages"] };

      Assert.That(FileManager.IsPathReplaced("in_game", "common", "languages"), Is.True);
   }

   [Test]
   public void IsPathReplaced_MatchesDirectoryWhenFileNameIsIncluded()
   {
      CoreData.ModMetadata = new("TestMod") { ReplacePaths = ["in_game/map_data"] };

      Assert.That(FileManager.IsPathReplaced("in_game", "map_data", "definitions.txt"), Is.True);
   }

   [Test]
   public void IsPathReplaced_IgnoresCaseAndTrailingSeparators()
   {
      CoreData.ModMetadata = new("TestMod") { ReplacePaths = ["IN_GAME/Common/Religions/"] };

      Assert.That(FileManager.IsPathReplaced("in_game", "common", "religions"), Is.True);
   }

   [Test]
   public void IsPathReplaced_ReturnsFalseForNonMatchingPath()
   {
      CoreData.ModMetadata = new("TestMod") { ReplacePaths = ["in_game/common/languages"] };

      Assert.That(FileManager.IsPathReplaced("in_game", "common", "cultures"), Is.False);
   }

   [Test]
   public void IsPathReplaced_ReturnsFalseWhenModMetadataIsNull()
   {
      CoreData.ModMetadata = null!;

      Assert.That(FileManager.IsPathReplaced("in_game", "common", "languages"), Is.False);
   }

   [Test]
   public void FileDescriptor_DefinedPaths_AreLoadedOnlyOnceAndTrackLoadedState()
   {
      var folder = Path.Combine(_tempRoot, "in_game", "gfx", "map", "map_objects");
      Directory.CreateDirectory(folder);
      File.WriteAllText(Path.Combine(folder, "a.txt"), string.Empty);
      File.WriteAllText(Path.Combine(folder, "b.txt"), string.Empty);

      FileManager.ModDataSpace = new("TestMod", _tempRoot.Split(Path.DirectorySeparatorChar), DataSpace.AccessType.ReadWrite);

      var descriptor = new FileDescriptor(["in_game", "gfx", "map", "map_objects"],
                                          new("TestObjects", "txt", "#"),
                                          [],
                                          false,
                                          ["a.txt", "b.txt"]);

      Assert.That(descriptor.HasLoadedFiles, Is.False);

      var firstRead = descriptor.Files;
      var secondRead = descriptor.Files;

      Assert.That(firstRead, Has.Count.EqualTo(2));
      Assert.That(secondRead, Has.Count.EqualTo(2));
      Assert.That(descriptor.HasLoadedFiles, Is.True);

      descriptor.Reset();
      Assert.That(descriptor.HasLoadedFiles, Is.False);
   }
}
