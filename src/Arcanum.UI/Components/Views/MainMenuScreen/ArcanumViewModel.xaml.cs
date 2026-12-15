#region

using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using Arcanum.Core.CoreSystems.IO;
using Arcanum.Core.CoreSystems.ProjectFileUtil.Mod;
using Arcanum.Core.CoreSystems.SavingSystem.Util;
using Arcanum.Core.GlobalStates;
using Arcanum.Core.Utils.vdfParser;
using Arcanum.UI.Components.StyleClasses;
using Arcanum.UI.Components.UserControls.MainMenuScreen;
using Arcanum.UI.Components.Windows.PopUp;

#endregion

namespace Arcanum.UI.Components.Views.MainMenuScreen;

public partial class ArcanumViewModel
{
   public ObservableCollection<BaseModItem> BaseMods { get; set; } = [];
   public ObservableCollection<BookmarkInfo> AvailableBookmarks { get; set; } = [];

   private readonly MainMenuViewModel _mainMenuViewModel;
   private readonly List<ProjectFileDescriptor> _recentProjectDescriptors = [];

   public ArcanumViewModel(List<ProjectFileDescriptor> descriptors, MainMenuViewModel mainMenuViewModel)
   {
      _mainMenuViewModel = mainMenuViewModel;
      InitializeComponent();

      DataContext = this;
      VanillaFolderTextBox.Text = VdfParser.GetEu5Path();
      VanillaFolderTextBox.TextChanged += (_, _) => RefreshAvailableBookmarks();
      ModFolderTextBox.TextChanged += (_, _) => RefreshAvailableBookmarks();
      BaseMods.CollectionChanged += (_, _) => RefreshAvailableBookmarks();

      RefreshAvailableBookmarks();

      descriptors.Sort();

      _recentProjectDescriptors.AddRange(descriptors);
      SetRecentProjects();
   }

   public void RefreshAvailableBookmarks(string? preferredBookmark = null)
   {
      var currentKey = preferredBookmark ?? (BookmarkComboBox.SelectedItem as BookmarkInfo)?.Key;

      var vanillaText = VanillaFolderTextBox.Text?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) ?? string.Empty;
      var modText = ModFolderTextBox.Text?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) ?? string.Empty;

      var vanillaSpace = string.IsNullOrWhiteSpace(vanillaText)
                            ? DataSpace.Empty
                            : new("Vanilla", vanillaText.Split(Path.DirectorySeparatorChar), DataSpace.AccessType.ReadOnly);
      var modSpace = string.IsNullOrWhiteSpace(modText)
                        ? DataSpace.Empty
                        : new("Mod", modText.Split(Path.DirectorySeparatorChar), DataSpace.AccessType.ReadWrite);
      var deps = BaseMods.Select(b => b.DataSpace).ToList();

      var discovered = BookmarkManager.DiscoverBookmarks(vanillaSpace, deps, modSpace);
      AvailableBookmarks.Clear();
      foreach (var bm in discovered)
         AvailableBookmarks.Add(bm);

      BookmarkComboBox.SelectedItem = BookmarkManager.ResolveBookmark(discovered, currentKey);
   }

   private void SetRecentProjects(int start = 0)
   {
      for (var i = start; i < Math.Min(4, _recentProjectDescriptors.Count); i++)
         RecentProjectsPanel.Children.Add(new RecentProjectCard(_recentProjectDescriptors[i], _mainMenuViewModel));
   }

   private void AddBaseMod(BaseModItem item) => BaseMods.Add(item);

   private void RemoveBaseMod(BaseModItem item) => BaseMods.Remove(item);

   public void RemoveRecentProject(ProjectFileDescriptor descriptor)
   {
      var card = RecentProjectsPanel.Children
                                    .OfType<RecentProjectCard>()
                                    .FirstOrDefault(c => Equals(c.Descriptor, descriptor));

      if (card != null)
      {
         RecentProjectsPanel.Children.Remove(card);
         _recentProjectDescriptors.Remove(descriptor);
      }

      AppData.MainMenuScreenDescriptor.ProjectFiles.Remove(descriptor);
      if (AppData.MainMenuScreenDescriptor.LastProjectFile == descriptor.ModName)
         AppData.MainMenuScreenDescriptor.LastProjectFile = null;

      AddMoreRecentProjects();
   }

   private void AddMoreRecentProjects()
   {
      var cardCount = RecentProjectsPanel.Children.OfType<RecentProjectCard>().Count();
      SetRecentProjects(cardCount);
   }

   private void VanillaFolderButton_Click(object sender, RoutedEventArgs e)
   {
      var defaultPath = VdfParser.GetEu5Path();
      var path = IO.SelectFolder(defaultPath, "Select the EU5 vanilla folder");
      if (path is not null && !path.EndsWith("game", StringComparison.InvariantCultureIgnoreCase))
      {
         MBox.Show("The selected folder must be the game folder. (./Europa Universalis V/game)", "Invalid folder");
         var combine = Path.Combine(path, "game");
         if (path.EndsWith("common\\Europa Universalis V", StringComparison.InvariantCultureIgnoreCase) && Path.Exists(combine))
         {
            path = combine;
         }
      }

      VanillaFolderTextBox.Text = path ?? string.Empty;
   }

   private void ModFolderButton_Click(object sender, RoutedEventArgs e)
   {
      var modPath = IO.SelectFolder(IO.GetUserModFolderPath, "Select mod folder");
      ModFolderTextBox.Text = modPath ?? string.Empty;
   }

   private void AddBaseModButton_Click(object sender, RoutedEventArgs e)
   {
      var newItemPath = IO.SelectFolder(IO.GetUserModFolderPath, "Select a base mod folder");
      var dataSpace = BaseModItem.CreateBaseModDataSpace(newItemPath ?? string.Empty);

      if (string.IsNullOrEmpty(newItemPath) ||
          BaseMods.Any(item => Equals(item.DataSpace, dataSpace)) ||
          !dataSpace.IsValid)
         return;

      var newItem = new BaseModItem(RemoveBaseMod) { DataSpace = dataSpace };

      AddBaseMod(newItem);
   }

   public void ClearUi()
   {
      ModFolderTextBox.Text = string.Empty;
      VanillaFolderTextBox.Text = AppData.MainMenuScreenDescriptor.LastVanillaPath?.FullPath ?? string.Empty;

      BaseMods.Clear();
      BaseModsListBox.ItemsSource = BaseMods;
      RefreshAvailableBookmarks();
   }

   public void DescriptorToUi(ProjectFileDescriptor descriptor)
   {
      ModFolderTextBox.Text = Path.Combine(descriptor.ModPath.Path);
      VanillaFolderTextBox.Text = Path.Combine(descriptor.VanillaPath.Path);

      BaseMods.Clear();
      foreach (var baseMod in descriptor.RequiredMods)
      {
         var item = new BaseModItem(RemoveBaseMod) { DataSpace = baseMod };
         AddBaseMod(item);
      }

      RefreshAvailableBookmarks(descriptor.SelectedBookmark);
   }
}

public class ZeroToVisibilityConverter : IValueConverter
{
   public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
   {
      if (value is int count)
         return count == 0 ? Visibility.Visible : Visibility.Collapsed;

      return Visibility.Collapsed;
   }

   public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotImplementedException();
}