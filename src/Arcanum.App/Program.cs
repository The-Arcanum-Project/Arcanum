#region

using System.Diagnostics;
using System.Windows;
using Arcanum.Core.CoreSystems.ErrorSystem;
using Arcanum.Core.CoreSystems.Parsing.ParsingMaster;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.FlowControlServices;
using Arcanum.Core.GlobalStates;
using Arcanum.UI;
using Arcanum.UI.Commands;
using Arcanum.UI.Components.StyleClasses;
using Arcanum.UI.Components.Windows.MainWindows;
using Arcanum.UI.Components.Windows.MinorWindows.CrashHandler;
using Common.Logger;
using Common.UI;

#endregion

namespace Arcanum.App;

internal static class Program
{
   /// <summary>
   ///    The main entry point for the application.
   /// </summary>
   [STAThread]
   private static void Main(string[] args) // CHANGED: Added args
   {
      try
      {
         InternalApplicationRun(args);
      }
      catch (Exception e)
      {
#if DEBUG
         if (!DebugConfig.Settings.ProduceCrashLogs)
            throw;
#endif
         // In headless mode, write to console too
         if (args.Contains("--headless") || args.Contains("-batch"))
         {
            ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, $"CRITICAL ERROR: {e.Message}");
            ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, e.StackTrace ?? string.Empty);
         }

         CrashHandler.Show(e);
         Application.Current?.Shutdown(1);
      }
   }

   private static void InternalApplicationRun(string[] args)
   {
      var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose };
      _ = typeof(BaseWindow);
      LoadApplicationResources(app);

      AppData.IsHeadless = args.Contains("--headless") || args.Contains("-h");

      // Initialize Plugin Host and Lifecycle Manager
      var pluginHost = new PluginHost.PluginHost();
      UiHandlesInjector.InjectUiHandles();
      UIHandle.Instance.UIUtils.SetStartupScreen(true);
      LifecycleManager.Instance.DebugInit();
      CommandRegistry.Initialize();
      LifecycleManager.Instance.RunStartUpSequence(pluginHost);
      var clean = false;

      if (AppData.IsHeadless)
         // --- HEADLESS MODE ---
         try
         {
            ConsoleHelper.InitConsole();
            var config = ArgumentParser.ParseArguments(args);
            if (!config.IsValid)
            {
               ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, "Invalid startup configuration for headless mode.");
               Environment.ExitCode = 1;
               return;
            }

            ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, "Init FileManager...");
            if (!string.IsNullOrWhiteSpace(config.ProjectName))
            {
               var project = AppData.MainMenuScreenDescriptor.ProjectFiles
                                    .FirstOrDefault(p => p.ModName.Equals(config.ProjectName,
                                                                          StringComparison.OrdinalIgnoreCase));
               if (project == null)
               {
                  var known = string.Join(", ", AppData.MainMenuScreenDescriptor.ProjectFiles.Select(p => p.ModName));
                  ArcLog.WriteLine(CommonLogSource.PRT,
                                   LogLevel.ERR,
                                   $"Project '{config.ProjectName}' not found. Available projects: [{known}]");
                  Environment.ExitCode = 1;
                  return;
               }

               if (!project.Validate(out var validationErrors))
               {
                  ArcLog.WriteLine(CommonLogSource.PRT,
                                   LogLevel.ERR,
                                   $"Project '{config.ProjectName}' is invalid:\n" +
                                   string.Join("\n", validationErrors.Select(err => $"  - {err}")));
                  Environment.ExitCode = 1;
                  return;
               }

               project.LoadToApplication();
               if (!string.IsNullOrWhiteSpace(config.Bookmark))
                  BookmarkManager.InitializeForCurrentProject(config.Bookmark);
            }
            else
            {
               Debug.Assert(config.ModPath != null);
               FileManager.InitHeadlessMode(config.ModPath, config.BaseMods, config.Bookmark);
            }

            ArcLog.WriteLine(CommonLogSource.PRT,
                             LogLevel.INF,
                             $"Active bookmark: {BookmarkManager.ActiveBookmark.DisplayName} ({BookmarkManager.ActiveBookmark.SetupFolder})");

            var success = RunHeadlessLogic(config.SwitchBookmark).GetAwaiter().GetResult();
            if (!success)
               Environment.ExitCode = 1;

            ArcLog.WriteLine(CommonLogSource.PRT,
                             LogLevel.INF,
                             success ? "Logic executed successfully." : "Logic finished with errors.");

            if (config.Clean)
               ConsoleHelper.SafeClear();
            ErrorManager.PrintDiagnosticsToConsole(config.Clean);
            clean = config.Clean;
         }
         catch (Exception ex)
         {
            ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, $"Error during headless execution: {ex.Message}");
            Environment.ExitCode = 1;
         }
         finally
         {
            if (!clean)
               ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, "Shutting down...");
            ArcLog.DequeueAll();
            LifecycleManager.Instance.RunShutdownSequence();
            ConsoleHelper.ReleaseConsole();
            app.Shutdown(Environment.ExitCode);
         }
      else
      {
         // --- GUI MODE ---
         app.ShutdownMode = ShutdownMode.OnLastWindowClose;

         var mw = new MainMenuScreen();
         app.MainWindow = mw;

         mw.Show();
         app.Run();

         LifecycleManager.Instance.RunShutdownSequence();
      }
   }

   private static async Task<bool> RunHeadlessLogic(string? switchBookmark = null)
   {
      var success = await ParsingMaster.Instance.ExecuteAllParsingSteps();
      ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, success ? "Parsing completed successfully." : "Parsing failed.");

      if (!success || string.IsNullOrWhiteSpace(switchBookmark))
         return success;

      var target = BookmarkManager.ResolveBookmark(BookmarkManager.AvailableBookmarks, switchBookmark);
      ArcLog.WriteLine(CommonLogSource.PRT,
                       LogLevel.INF,
                       $"Live-switching bookmark to '{target.DisplayName}' ({target.SetupFolder})...");
      var switchSuccess = BookmarkManager.SwitchBookmarkLive(target);
      ArcLog.WriteLine(CommonLogSource.PRT,
                       LogLevel.INF,
                       switchSuccess ? "Live bookmark switch completed successfully." : "Live bookmark switch failed.");
      return switchSuccess;
   }

   private static void LoadApplicationResources(Application app)
   {
      const string uiAssemblyName = "Arcanum_UI";

      var resources = new[]
      {
         $"/{uiAssemblyName};component/Assets/ArcanumShared/DefaultPalette.xaml", $"/{uiAssemblyName};component/Assets/ArcanumShared/DefaultFonts.xaml",
         $"/{uiAssemblyName};component/Assets/ArcanumShared/DefaultGeometry.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseButton.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseTextBoxStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseComboboxStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Specific/BorderlessComboBox.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseCheckBox.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseScrollbar.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseListBox.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseTextBlock.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseTabControl.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Specific/StackPanelStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseToolTip.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseMenuStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseMenuItemStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseGridSplitter.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseContextMenu.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseDataGrid.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseToggleButton.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseCommandTextBlock.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Specific/CenteredTabControlStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/BaseTreeView.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseListView.xaml",
         $"/{uiAssemblyName};component/Components/UserControls/BaseControls/AutoCompleteBox/AutoCompleteComboBoxStyle.xaml",
         $"/{uiAssemblyName};component/Components/Styles/Base/MarkdownStyles.xaml", $"/{uiAssemblyName};component/Components/Styles/Base/BaseExpander.xaml",
      };

      foreach (var path in resources)
      {
         var uri = new Uri(path, UriKind.RelativeOrAbsolute);
         var dict = new ResourceDictionary { Source = uri };
         app.Resources.MergedDictionaries.Add(dict);
      }
   }
}