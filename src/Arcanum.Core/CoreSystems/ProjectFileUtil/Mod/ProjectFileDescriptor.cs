#region

using System.Text.Json.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Arcanum.Core.CoreSystems.Parsing.DocumentsLoading;
using Arcanum.Core.CoreSystems.SavingSystem.Util;

#endregion

// ReSharper disable NonReadonlyMemberInGetHashCode

namespace Arcanum.Core.CoreSystems.ProjectFileUtil.Mod;

public class ProjectFileDescriptor : IComparable<ProjectFileDescriptor>
{
   public string ModName { get; set; }
   public DataSpace ModPath { get; set; }

   public DataSpace VanillaPath { get; set; }
   public bool IsSubMod { get; set; }
   public List<DataSpace> RequiredMods { get; set; } = [];
   public DateTime LastModified { get; set; }
   public string? SelectedBookmark { get; set; }

   /// <summary>
   /// Only meant for serialization purposes.
   /// </summary>
   [JsonConstructor]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
   public ProjectFileDescriptor()
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
   {
   }

   public ProjectFileDescriptor(string modName, DataSpace modPath, DataSpace vanillaPath)
   {
      ModName = modName;
      ModPath = modPath;
      VanillaPath = vanillaPath;
      LastModified = DateTime.Now;
   }

   public ProjectFileDescriptor(string modName, DataSpace modPath, List<DataSpace> requiredMods, DataSpace vanillaPath)
   {
      ModName = modName;
      ModPath = modPath;
      IsSubMod = requiredMods.Count > 0;
      RequiredMods = requiredMods;
      VanillaPath = vanillaPath;
      LastModified = DateTime.Now;
   }

   public void UpdateLastModified() => LastModified = DateTime.Now;

   public override string ToString()
   {
      return $"{ModName} (SubMod: {IsSubMod}, RequiredMods: {string.Join(", ", RequiredMods)})";
   }

   public int CompareTo(ProjectFileDescriptor? other)
   {
      return other is null
                ? 1
                : LastModified.CompareTo(other.LastModified);
   }

   public override bool Equals(object? obj)
   {
      if (obj is ProjectFileDescriptor other)
         return ModName == other.ModName &&
                IsSubMod == other.IsSubMod &&
                ModPath == other.ModPath &&
                RequiredMods.SequenceEqual(other.RequiredMods);

      return false;
   }

   public override int GetHashCode()
   {
      var hash = new HashCode();
      hash.Add(ModName);
      hash.Add(VanillaPath);
      hash.Add(IsSubMod);
      hash.Add(ModPath);
      foreach (var mod in RequiredMods)
         hash.Add(mod);
      return hash.ToHashCode();
   }

   public static ProjectFileDescriptor GatherFromState()
   {
      // TODO: Implement the logic to gather the current state of the application
      // This method should gather the necessary data from the current state of the application
      // and return a new ProjectFileDescriptor instance.
      // For now, we will return a placeholder instance.
      return new("DefaultMod",
                 new("example", [], DataSpace.AccessType.ReadOnly),
                 [new("example", [], DataSpace.AccessType.ReadOnly), new("example", [], DataSpace.AccessType.ReadOnly),],
                 new("example", [], DataSpace.AccessType.ReadOnly));
   }

   public static bool operator <(ProjectFileDescriptor left, ProjectFileDescriptor right) => left.LastModified < right.LastModified;

   public static bool operator >(ProjectFileDescriptor left, ProjectFileDescriptor right) => left.LastModified > right.LastModified;

   private static readonly (string[] PathParts, bool IsDirectory)[] RequiredGameEntries =
   [
      (["in_game", "map_data", "default.map"], false), (["in_game", "map_data", "locations.png"], false),
      (["in_game", "map_data", "definitions.txt"], false), (["in_game", "map_data", "named_locations"], true),
      (["main_menu", "common", "named_colors"], true), (["main_menu", "setup"], true),
   ];

   public bool IsValid() => Validate(out _);

   /// <summary>
   ///    Validates that the mod, vanilla, and required mod paths exist and contain all required EU5 files
   ///    and at least one loadable bookmark setup folder.
   /// </summary>
   public bool Validate(out List<string> errors)
   {
      errors = [];

      if (string.IsNullOrWhiteSpace(ModName))
         errors.Add("Mod name is empty.");

      if (!ModPath.IsValid)
         errors.Add($"Mod folder does not exist: '{ModPath.FullPath}'.");

      if (!VanillaPath.IsValid)
         errors.Add($"Vanilla game folder does not exist: '{VanillaPath.FullPath}'.");

      foreach (var req in RequiredMods)
         if (!req.IsValid)
            errors.Add($"Base mod folder does not exist: '{req.FullPath}'.");

      if (errors.Count > 0)
         return false;

      List<DataSpace> spaces = [VanillaPath, .. RequiredMods, ModPath];

      foreach (var (parts, isDirectory) in RequiredGameEntries)
      {
         var found = spaces.Any(space =>
         {
            var full = Path.Combine([space.FullPath, .. parts]);
            return isDirectory ? Directory.Exists(full) : File.Exists(full);
         });

         if (!found)
            errors.Add($"Missing required game {(isDirectory ? "folder" : "file")}: '{string.Join('/', parts)}'.");
      }

      var discoveredBookmarks = BookmarkManager.DiscoverBookmarks(VanillaPath, RequiredMods, ModPath);
      var targetBookmark = BookmarkManager.ResolveBookmark(discoveredBookmarks, SelectedBookmark);
      var hasSetupFiles = spaces.Any(space =>
      {
         var setupDir = Path.Combine([space.FullPath, .. targetBookmark.LocalPath]);
         return Directory.Exists(setupDir) && Directory.GetFiles(setupDir, "*.txt").Length > 0;
      });

      if (!hasSetupFiles)
         errors.Add($"No setup .txt files found for bookmark '{targetBookmark.DisplayName}' at '{string.Join('/', targetBookmark.LocalPath)}'.");

      return errors.Count == 0;
   }

   public ImageSource ModThumbnailOrDefault()
   {
      var metadata = ExistingModsLoader.ParseModMetadata(ModPath.FullPath);
      var thumbnailPath = Path.Combine(ModPath.FullPath, ".metadata", metadata?.ThumbnailPath ?? string.Empty);
      if (!File.Exists(thumbnailPath))
         return new BitmapImage(new("/Arcanum_UI;component/Assets/Logo/ArcanumForeColor.png",
                                    UriKind.RelativeOrAbsolute));

      return new BitmapImage(new(thumbnailPath, UriKind.Absolute));
   }
}