using Arcanum.Core.CoreSystems.ErrorSystem;
using Arcanum.Core.CoreSystems.ErrorSystem.BaseErrorTypes;
using Arcanum.Core.CoreSystems.Parsing.ParsingHelpers.ArcColor;
using Arcanum.Core.CoreSystems.Parsing.Steps.MainMenu.Common;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.Util;

namespace UnitTests.CoreSystems.Parsing;

[TestFixture]
public class ColorParserTests
{
   private string _tempRoot = string.Empty;
   private DataSpace _modDataSpace = DataSpace.Empty;
   private FileDescriptor _descriptor = FileDescriptor.Empty;
   private string _sharedKey = string.Empty;
   private string _fileAOnlyKey = string.Empty;
   private string _fileBOnlyKey = string.Empty;

   [SetUp]
   public void SetUp()
   {
      ErrorManager.ClearLog();
      var suffix = Guid.NewGuid().ToString("N");
      _sharedKey = $"ut_shared_{suffix}";
      _fileAOnlyKey = $"ut_a_only_{suffix}";
      _fileBOnlyKey = $"ut_b_only_{suffix}";

      _tempRoot = Path.Combine(Path.GetTempPath(), $"ArcanumColorTests_{suffix}");
      var colorsDir = Path.Combine(_tempRoot, "main_menu", "common", "named_colors");
      Directory.CreateDirectory(colorsDir);
      _modDataSpace = new("TestMod", _tempRoot.Split(Path.DirectorySeparatorChar), DataSpace.AccessType.ReadWrite);
      _descriptor = new(["main_menu", "common", "named_colors"],
                        new("colors", "txt", "#"),
                        [],
                        false);
   }

   [TearDown]
   public void TearDown()
   {
      ColorResolver.Instance.RemoveColor(_sharedKey);
      ColorResolver.Instance.RemoveColor(_fileAOnlyKey);
      ColorResolver.Instance.RemoveColor(_fileBOnlyKey);
      ErrorManager.ClearLog();
      if (Directory.Exists(_tempRoot))
         Directory.Delete(_tempRoot, true);
   }

   private Eu5FileObj CreateColorFile(string fileName, string content)
   {
      string[] localPath = ["main_menu", "common", "named_colors"];
      var fullPath = Path.Combine(_tempRoot, Path.Combine(localPath), fileName);
      File.WriteAllText(fullPath, content);
      return new(new(localPath, fileName, _modDataSpace), _descriptor);
   }

   [Test]
   public void UnloadSingleFileContent_RemovesOnlyColorsAddedByThatFile()
   {
      var fileA = CreateColorFile("01_a.txt",
                                  $"colors = {{\n   {_sharedKey} = rgb {{ 10 20 30 }}\n   {_fileAOnlyKey} = rgb {{ 40 50 60 }}\n}}");
      var fileB = CreateColorFile("02_b.txt",
                                  $"colors = {{\n   {_sharedKey} = rgb {{ 70 80 90 }}\n   {_fileBOnlyKey} = rgb {{ 100 110 120 }}\n}}");

      var parser = new ColorParser([]);
      Assert.That(parser.LoadSingleFile(fileA, null), Is.True);
      Assert.That(parser.LoadSingleFile(fileB, null), Is.False); // duplicate _sharedKey

      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_sharedKey), Is.True);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileAOnlyKey), Is.True);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileBOnlyKey), Is.True);

      // Unloading fileB must remove _fileBOnlyKey without removing _sharedKey (owned by fileA).
      Assert.That(parser.UnloadSingleFileContent(fileB, _descriptor, null), Is.True);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileBOnlyKey), Is.False);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_sharedKey), Is.True);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileAOnlyKey), Is.True);

      // Unloading fileA removes _sharedKey and _fileAOnlyKey.
      Assert.That(parser.UnloadSingleFileContent(fileA, _descriptor, null), Is.True);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_sharedKey), Is.False);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileAOnlyKey), Is.False);
   }

   [Test]
   public void ReloadAfterUnload_DoesNotEmitDuplicateColorDiagnostics()
   {
      var fileA = CreateColorFile("01_reload.txt",
                                  $"colors = {{\n   {_fileAOnlyKey} = rgb {{ 10 20 30 }}\n}}");

      var parser = new ColorParser([]);
      Assert.That(parser.LoadSingleFile(fileA, null), Is.True);
      Assert.That(parser.UnloadSingleFileContent(fileA, _descriptor, null), Is.True);
      ErrorManager.ClearLog();

      Assert.That(parser.LoadSingleFile(fileA, null), Is.True);
      Assert.That(ErrorManager.Diagnostics.Any(d => d.Descriptor.Id == ParsingError.Instance.DuplicateColorDefinition.Id), Is.False);
      Assert.That(ColorResolver.Instance.ColorMap.ContainsKey(_fileAOnlyKey), Is.True);
   }
}
