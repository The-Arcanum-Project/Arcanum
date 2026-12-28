#region

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;
using Microsoft.CodeAnalysis.Testing.Verifiers;
using DiagnosticDescriptor = Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticDescriptor;
using DiagnosticSeverity = Microsoft.CodeAnalysis.DiagnosticSeverity;

#endregion

// ReSharper disable RedundantNameQualifier

namespace UnitTests;

[TestFixture]
[TestOf(typeof(DiagnosticArgsAnalyzer.DiagnosticArgsAnalyzer))]
public class DiagnosticArgsAnalyzerTest
{
   private static CSharpAnalyzerTest<DiagnosticArgsAnalyzer.DiagnosticArgsAnalyzer, NUnitVerifier> CreateAnalyzerTest(
      string testCode,
      params DiagnosticResult[] expected)
   {
      var test = new CSharpAnalyzerTest<DiagnosticArgsAnalyzer.DiagnosticArgsAnalyzer, NUnitVerifier>
      {
         TestCode = testCode, ReferenceAssemblies = new("net10.0"),
      };

      foreach (var diag in expected)
         test.ExpectedDiagnostics.Add(diag);

      // Reference the local .NET 10 runtime assemblies to match Arcanum.Core's target framework
      var tpa = (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string)?.Split(Path.PathSeparator) ?? [];
      foreach (var path in tpa)
         if (File.Exists(path))
            test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(path));

      test.TestState.AdditionalReferences.Add(typeof(DiagnosticDescriptor).Assembly);
      return test;
   }

   [Test]
   [Obsolete("Obsolete")]
   public async Task TooFewArguments_ShouldTriggerDiagnostic()
   {
      var testCode = @"
class C
{
    void M()
    {
        var descriptor = new Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticDescriptor(
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticCategory.Miscellaneous,
            1,
            ""DA001"",
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticSeverity.Error,
            ""Message {0} {1}"",
            ""Parsing some shit"",
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticReportSeverity.Silent);

        // Call CreateAndHandle with too few arguments
        CreateAndHandle(null, descriptor, () => {}, 42);
    }

    void CreateAndHandle(object context, 
                         Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticDescriptor descriptor,
                         System.Action action,
                         params object[] args) {}
}";

      var expected = new DiagnosticResult("DA001", DiagnosticSeverity.Error)
                    .WithSpan(16, 9, 16, 56) // line/column of the CreateAndHandle call
                    .WithArguments("1", "2", "<2 unnamed arguments>");

      var test = CreateAnalyzerTest(testCode, expected);
      await test.RunAsync();
   }

   [Test]
   [Obsolete("Obsolete")]
   public async Task CorrectNumberOfArguments_ShouldNotTriggerDiagnostic()
   {
      var testCode = @"
class C
{
    void M()
    {
        var descriptor = new Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticDescriptor(
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticCategory.Miscellaneous,
            1,
            ""DA001"",
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticSeverity.Error,
            ""Message {0} {1}"",
            ""Parsing some shit"",
            Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticReportSeverity.Silent);

        // Correct number of arguments
        var exception = new Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics.DiagnosticException(descriptor, 42, 99);
    }
}";

      var test = CreateAnalyzerTest(testCode);
      await test.RunAsync(); // should pass with zero diagnostics
   }
}