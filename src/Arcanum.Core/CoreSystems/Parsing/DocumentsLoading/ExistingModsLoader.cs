#region

using System.Text.Json;
using Arcanum.Core.CoreSystems.SavingSystem;

#endregion

namespace Arcanum.Core.CoreSystems.Parsing.DocumentsLoading;

public static class ExistingModsLoader
{
   private const string DEFAULT_VERSION = "1.0.0";

   public static List<ModMetadata> LoadExistingMods()
   {
      var allModFolders = IO.IO.GetDirectories(FileManager.GetDocumentsPath("mod"));
      if (allModFolders.Count == 0)
         return [];

      List<ModMetadata> existingMods = [];
      foreach (var modFolder in allModFolders)
      {
         var metadata = ParseModMetadata(modFolder);
         if (metadata != null)
            existingMods.Add(metadata);
      }

      return existingMods;
   }

   public static ModMetadata? ParseModMetadata(string modFolder)
   {
      var modPath = Path.Combine(modFolder, ".metadata", "metadata.json");
      var content = IO.IO.ReadAllTextUtf8(modPath);
      if (string.IsNullOrEmpty(content))
         return null;

      using var doc = JsonDocument.Parse(content);
      var root = doc.RootElement;

      if (!root.TryGetProperty("name", out var nameProp) || nameProp.ValueKind != JsonValueKind.String)
         return null;

      var modName = nameProp.GetString();
      if (string.IsNullOrEmpty(modName))
         return null;

      var metadata = new ModMetadata(modName);

      var hasId = root.TryGetProperty("id", out _);
      metadata.Id = !hasId ? string.Empty : root.GetProperty("id").GetString() ?? string.Empty;

      var hasDescription = root.TryGetProperty("short_description", out _);
      metadata.ShortDescription = !hasDescription
                                     ? string.Empty
                                     : root.GetProperty("short_description").GetString() ?? string.Empty;

      var hasVersion = root.TryGetProperty("version", out _);
      metadata.Version = !hasVersion ? DEFAULT_VERSION : root.GetProperty("version").GetString() ?? DEFAULT_VERSION;

      var hasSupportedGameVersion = root.TryGetProperty("supported_game_version", out _);
      metadata.SupportedGameVersion = !hasSupportedGameVersion
                                         ? DEFAULT_VERSION
                                         : root.GetProperty("supported_game_version").GetString() ?? DEFAULT_VERSION;

      var hasTags = root.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array;
      metadata.Tags = !hasTags
                         ? []
                         : tags
                          .EnumerateArray()
                          .Where(tag => tag.ValueKind == JsonValueKind.String)
                          .Select(tag => tag.GetString() ?? string.Empty)
                          .ToArray();

      var hasPicture = root.TryGetProperty("picture", out var picture) && picture.ValueKind == JsonValueKind.String;
      metadata.ThumbnailPath = !hasPicture ? string.Empty : picture.GetString() ?? string.Empty;

      var hasDependencies = root.TryGetProperty("relationships", out var dependencies) &&
                            dependencies.ValueKind == JsonValueKind.Array;
      metadata.Dependencies = !hasDependencies ? [] : ParseDependencies(dependencies);

      var hasCustomData = root.TryGetProperty("game_custom_data", out _);
      if (!hasCustomData)
      {
         metadata.IsMultiplayerSynchronized = false;
         metadata.ReplacePaths = [];
         return metadata;
      }

      var gameCustomData = root.GetProperty("game_custom_data");

      var hasIsMultiplayerSynchronized =
         gameCustomData.TryGetProperty("multiplayer_synchronized", out var multiplayerSynchronized) &&
         multiplayerSynchronized.ValueKind is JsonValueKind.True or JsonValueKind.False;

      metadata.IsMultiplayerSynchronized =
         hasIsMultiplayerSynchronized && multiplayerSynchronized.GetBoolean();

      var hasReplacePaths = gameCustomData.TryGetProperty("replace_paths", out var replacePaths) &&
                            replacePaths.ValueKind == JsonValueKind.Array;
      metadata.ReplacePaths = !hasReplacePaths
                                 ? []
                                 : replacePaths
                                  .EnumerateArray()
                                  .Where(path => path.ValueKind == JsonValueKind.String)
                                  .Select(path => path.GetString() ?? string.Empty)
                                  .ToArray();

      return metadata;
   }

   private static string[] ParseDependencies(JsonElement dependencies)
   {
      List<string> result = [];
      foreach (var dep in dependencies.EnumerateArray())
      {
         if (dep.ValueKind == JsonValueKind.String)
         {
            var value = dep.GetString();
            if (!string.IsNullOrEmpty(value))
               result.Add(value);
            continue;
         }

         if (dep.ValueKind != JsonValueKind.Object)
            continue;

         if (dep.TryGetProperty("rel_type", out var relType) &&
             relType.ValueKind == JsonValueKind.String &&
             !string.Equals(relType.GetString(), "dependency", StringComparison.OrdinalIgnoreCase))
            continue;

         if (dep.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
         {
            var id = idProp.GetString();
            if (!string.IsNullOrEmpty(id))
            {
               result.Add(id);
               continue;
            }
         }

         if (dep.TryGetProperty("display_name", out var displayNameProp) &&
             displayNameProp.ValueKind == JsonValueKind.String)
         {
            var displayName = displayNameProp.GetString();
            if (!string.IsNullOrEmpty(displayName))
               result.Add(displayName);
         }
      }

      return [.. result];
   }
}