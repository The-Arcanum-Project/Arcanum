namespace Arcanum.Core.CoreSystems.SavingSystem.Util;

/// <summary>
///    Represents a selectable EU5 bookmark (or standalone setup subfolder under <c>main_menu/setup</c>).
/// </summary>
public sealed class BookmarkInfo : IEquatable<BookmarkInfo>
{
   public const string DEFAULT_BOOKMARK_KEY = "bookmark_1337";
   public const string DEFAULT_SETUP_FOLDER = "setup/1337";
   public const string LEGACY_SETUP_FOLDER = "setup/start";

   /// <summary>
   ///    Bookmark identifier from <c>main_menu/common/bookmarks</c> (e.g. <c>bookmark_1337</c>),
   ///    or the subfolder name (e.g. <c>1658</c>) for unlisted setup folders.
   /// </summary>
   public string Key { get; }

   /// <summary>
   ///    Path relative to <c>main_menu</c> using forward slashes (e.g. <c>setup/1337</c> or <c>setup/start</c>).
   /// </summary>
   public string SetupFolder { get; }

   /// <summary>
   ///    Path segments relative to the game/mod root (e.g. <c>["main_menu", "setup", "1337"]</c>).
   /// </summary>
   public string[] LocalPath { get; }

   public string? StartDate { get; }
   public string? EndDate { get; }

   /// <summary>
   ///    True if declared in <c>main_menu/common/bookmarks/*.txt</c>; false if discovered only as a folder under
   ///    <c>main_menu/setup/</c>.
   /// </summary>
   public bool IsDefinedInBookmarksFile { get; }

   public string FolderName => LocalPath.Length > 0 ? LocalPath[^1] : Key;

   public string DisplayName
   {
      get
      {
         if (!string.IsNullOrEmpty(StartDate))
            return $"{Key} ({StartDate})";

         return IsDefinedInBookmarksFile ? Key : $"{FolderName} (unlisted)";
      }
   }

   public BookmarkInfo(string key,
                       string setupFolder,
                       string? startDate = null,
                       string? endDate = null,
                       bool isDefinedInBookmarksFile = true)
   {
      Key = key;
      SetupFolder = NormalizeSetupFolder(setupFolder);
      var segments = SetupFolder.Split('/', StringSplitOptions.RemoveEmptyEntries);
      LocalPath = ["main_menu", .. segments];
      StartDate = startDate;
      EndDate = endDate;
      IsDefinedInBookmarksFile = isDefinedInBookmarksFile;
   }

   public static BookmarkInfo Default { get; } = new(DEFAULT_BOOKMARK_KEY, DEFAULT_SETUP_FOLDER, "1337.4.1", "1836.12.31");

   public static BookmarkInfo LegacyStart { get; } = new("start", LEGACY_SETUP_FOLDER, isDefinedInBookmarksFile: false);

   public static string NormalizeSetupFolder(string setupFolder)
   {
      var normalized = setupFolder.Trim().Trim('"').Replace('\\', '/').Trim('/');
      if (normalized.StartsWith("main_menu/", StringComparison.OrdinalIgnoreCase))
         normalized = normalized["main_menu/".Length..];
      return normalized;
   }

   public bool MatchesIdentifier(string? identifier)
   {
      if (string.IsNullOrWhiteSpace(identifier))
         return false;

      var normalized = NormalizeSetupFolder(identifier);
      return string.Equals(Key, identifier, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(SetupFolder, normalized, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(FolderName, identifier, StringComparison.OrdinalIgnoreCase);
   }

   public bool Equals(BookmarkInfo? other)
   {
      if (other is null)
         return false;
      if (ReferenceEquals(this, other))
         return true;

      return string.Equals(Key, other.Key, StringComparison.OrdinalIgnoreCase) &&
             string.Equals(SetupFolder, other.SetupFolder, StringComparison.OrdinalIgnoreCase);
   }

   public override bool Equals(object? obj) => Equals(obj as BookmarkInfo);

   public override int GetHashCode() => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Key),
                                                         StringComparer.OrdinalIgnoreCase.GetHashCode(SetupFolder));

   public override string ToString() => DisplayName;
}