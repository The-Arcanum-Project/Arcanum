using Arcanum.Core.CoreSystems.Common;
using Arcanum.Core.CoreSystems.ErrorSystem;
using Arcanum.Core.CoreSystems.ErrorSystem.Diagnostics;

namespace UnitTests.CoreSystems.ErrorHandling;

[TestFixture]
public class ErrorManagerConcurrencyTests
{
   [SetUp]
   public void SetUp() => ErrorManager.ClearLog();

   [TearDown]
   public void TearDown() => ErrorManager.ClearLog();

   [Test]
   public void AddToLog_ConcurrentCalls_DoNotLoseDiagnosticsOrThrow()
   {
      var descriptor = new DiagnosticDescriptor(DiagnosticCategory.Parsing,
                                                999,
                                                "Concurrency Test",
                                                DiagnosticSeverity.Error,
                                                "Message {0}",
                                                "Description {0}",
                                                DiagnosticReportSeverity.Silent);

      const int totalDiagnostics = 4000;

      Parallel.For(0,
                   totalDiagnostics,
                   i =>
                   {
                      ErrorManager.AddToLog(new Diagnostic(descriptor,
                                                           LocationContext.Empty,
                                                           DiagnosticSeverity.Error,
                                                           "TestAction",
                                                           $"Message {i}",
                                                           $"Description {i}"));
                   });

      Assert.That(ErrorManager.Diagnostics, Has.Count.EqualTo(totalDiagnostics));
   }
}
