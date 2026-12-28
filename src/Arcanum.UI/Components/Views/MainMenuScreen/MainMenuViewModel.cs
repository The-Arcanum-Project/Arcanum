#region

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Arcanum.Core.CoreSystems.ErrorSystem;
using Arcanum.Core.CoreSystems.ProjectFileUtil.Mod;
using Arcanum.Core.CoreSystems.SavingSystem;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GlobalStates;
using Arcanum.Core.Utils.vdfParser;
using Arcanum.UI.Components.Windows.PopUp;
using Arcanum.UI.Helpers;
using Common.UI.MBox;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static Arcanum.UI.Components.Windows.MainWindows.MainMenuScreen;

#endregion

namespace Arcanum.UI.Components.Views.MainMenuScreen;

public class MainMenuViewModel : ObservableObject
{
   internal MainMenuScreenView TargetedView { get; set; } = MainMenuScreenView.Home;

   internal StackPanel MainMenuStackPanel { get; set; } = null!;

   public RelayCommand HomeVc { get; set; }
   public RelayCommand ModforgeVc { get; set; }
   public RelayCommand FeatureVc { get; set; }
   public RelayCommand ArcanumVc { get; set; }
   public RelayCommand AboutUsVc { get; set; }
   public RelayCommand AttributionsVc { get; set; }

   public HomeViewModel HomeVm { get; set; }
   public ModforgeViewModel ModforgeVm { get; set; }
   public FeatureViewModel FeatureFm { get; set; }
   public ArcanumViewModel ArcanumVm { get; set; }
   public AboutUsViewModel AboutUsVm { get; set; }
   public AttributionsViewModel AttributionsVm { get; set; }

   public string LaunchButtonText => CurrentView switch
   {
      ArcanumViewModel => "Launch project:",
      _ => "Last Project:",
   };

   public Visibility IsNewProjectButtonVisible => CurrentView switch
   {
      ArcanumViewModel => Visibility.Collapsed,
      _ => Visibility.Visible,
   };

   public Visibility IsWindowVisible
   {
      get;
      set
      {
         if (value == field)
            return;

         field = value;
         OnPropertyChanged();
      }
   } = Visibility.Visible;

   public object CurrentView
   {
      get;
      private set
      {
         field = value;
         OnPropertyChanged();
         OnPropertyChanged(nameof(LaunchButtonText));
         OnPropertyChanged(nameof(IsNewProjectButtonVisible));
      }
   }

   public required Windows.MainWindows.MainMenuScreen MenuWindow { get; set; }

   public MainMenuViewModel()
   {
      HomeVm = new();
      ModforgeVm = new();
      FeatureFm = new();
      ArcanumVm = new(AppData.MainMenuScreenDescriptor.ProjectFiles, this);
      AboutUsVm = new();
      AttributionsVm = new();

      CurrentView = HomeVm;

      HomeVc = new(() => { SetCurrentView(MainMenuScreenView.Home); });
      FeatureVc = new(() => { SetCurrentView(MainMenuScreenView.Feature); });
      ModforgeVc = new(() => { SetCurrentView(MainMenuScreenView.Modforge); });
      ArcanumVc = new(() =>
      {
         SetCurrentView(MainMenuScreenView.Arcanum);
         if (string.IsNullOrEmpty(ArcanumVm.ModFolderTextBox.Text))
            ArcanumVm.VanillaFolderTextBox.Text =
               AppData.MainMenuScreenDescriptor.LastVanillaPath?.FullPath ?? VdfParser.GetEu5Path();
      });
      AboutUsVc = new(() => { SetCurrentView(MainMenuScreenView.AboutUs); });
      AttributionsVc = new(() => { SetCurrentView(MainMenuScreenView.Attributions); });
   }

   internal void SetCurrentView(MainMenuScreenView view)
   {
      Debug.Assert(MainMenuStackPanel != null, "MainMenuStackPanel should not be null");

      switch (view)
      {
         case MainMenuScreenView.Home:
            CurrentView = HomeVm;
            break;
         case MainMenuScreenView.Modforge:
            CurrentView = ModforgeVm;
            break;
         case MainMenuScreenView.Feature:
            CurrentView = FeatureFm;
            break;
         case MainMenuScreenView.Arcanum:
            CurrentView = ArcanumVm;
            break;
         case MainMenuScreenView.AboutUs:
            CurrentView = AboutUsVm;
            break;
         case MainMenuScreenView.Attributions:
            CurrentView = AttributionsVm;
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(view), view, null);
      }

      // Update the button state of the MainMenuStackPanel
      var buttons = MainMenuStackPanel.Children.OfType<RadioButton>().ToList();
      buttons.ForEach(button => button.IsChecked = false);

      if (buttons.Count > (int)view)
         ((RadioButton)MainMenuStackPanel.Children[(int)view]).IsChecked = true;

      TargetedView = view;
   }

   internal bool GetDescriptorFromInput(out ProjectFileDescriptor descriptor, out List<string> validationErrors)
   {
      // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
      var modWholeGrainPath = ArcanumVm.ModFolderTextBox.Text?.TrimEnd(Path.DirectorySeparatorChar) ?? string.Empty;
      var modPath = modWholeGrainPath.Split(Path.DirectorySeparatorChar);
      var modDataSpace = new DataSpace(Path.GetDirectoryName(ArcanumVm.ModFolderTextBox.Text) ?? string.Empty,
                                       modPath,
                                       DataSpace.AccessType.ReadWrite);

      // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
      var vanillaPath = ArcanumVm.VanillaFolderTextBox.Text?.TrimEnd(Path.DirectorySeparatorChar)
                                 .Split(Path.DirectorySeparatorChar) ?? [];
      var vanillaDataSpace = new DataSpace(Path.GetDirectoryName(ArcanumVm.VanillaFolderTextBox.Text) ?? string.Empty,
                                           vanillaPath,
                                           DataSpace.AccessType.ReadOnly);

      descriptor = new (Path.GetFileName(modWholeGrainPath),
                        modDataSpace,
                        ArcanumVm.BaseMods.Select(mod => mod.DataSpace).ToList(),
                        vanillaDataSpace) { SelectedBookmark = (ArcanumVm.BookmarkComboBox.SelectedItem as BookmarkInfo)?.Key };

      return descriptor.Validate(out validationErrors);
   }

   internal bool GetDescriptorFromInput(out ProjectFileDescriptor descriptor) => GetDescriptorFromInput(out descriptor, out _);

   // This is the main entry point for the Arcanum application from the main menu.
   // When creating a new project, this method will be called.
   // It validates the project file and launches into the main window of Arcanum
   // if all requirements are met.
   internal async Task LaunchArcanum(ProjectFileDescriptor descriptor)
   {
      ErrorManager.ClearLog();
      if (!descriptor.Validate(out var errors))
      {
         MBox.Show("Cannot launch project because required paths or files are missing:\n\n" +
                   string.Join("\n", errors.Select(err => $"• {err}")),
                   "Invalid Project Data",
                   MBoxButton.OK,
                   MessageBoxImage.Error);
         return;
      }
      
      // Set the new main screen
      ScreenManager.SetMainScreen();
      
      descriptor.LoadToApplication();
      // Save the paths to the MainMenuScreenDescriptor
      AppData.MainMenuScreenDescriptor.LastVanillaPath = descriptor.VanillaPath;
      AppData.MainMenuScreenDescriptor.LastProjectFile = descriptor.ModName;

      if (AppData.MainMenuScreenDescriptor.ProjectFiles
                 .Any(x => x.ModName.Equals(descriptor.ModName, StringComparison.OrdinalIgnoreCase)))
         AppData.MainMenuScreenDescriptor.ProjectFiles.RemoveAll(x => x.ModName.Equals(descriptor.ModName,
                                                                     StringComparison.OrdinalIgnoreCase));

      AppData.MainMenuScreenDescriptor.ProjectFiles.Add(descriptor);

      await MenuWindow.LoadAndTransferAsync();
   }
}