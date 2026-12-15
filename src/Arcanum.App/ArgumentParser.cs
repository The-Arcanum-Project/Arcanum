#region

using Common.Logger;

#endregion

namespace Arcanum.App;

public static class ArgumentParser
{
   internal static StartupOptions ParseArguments(string[] args)
   {
      // Supported Options and how to use them:
      // --headless / -h               : Run in headless mode (no UI)
      // --clean / -c                  : Clean temporary files on startup
      // --project / -p <name>         : Load a saved Arcanum project by name
      // --mod / -m <path>             : Specify the mod directory to load
      // --vanilla / -v <path>         : Specify a vanilla or base mod directory to include
      // --bookmark / -b <key|folder>  : Specify the initial bookmark to load (e.g. bookmark_1337 or 1658)
      // --switch-bookmark / -sb <key> : Live-switch to another bookmark after initial parsing to validate live switching

      var options = new StartupOptions();
      string? currentCommand = null;

      foreach (var arg in args)
      {
         if (arg.StartsWith('-'))
         {
            currentCommand = arg.ToLowerInvariant();

            // Handle Boolean Flags immediately
            if (currentCommand is "--headless" or "-h" or "-batch")
               options.IsHeadless = true;
            else if (currentCommand is "--clean" or "-c")
               options.Clean = true;

            continue; // Move to next arg, which might be a value
         }

         // Process Values based on the active command
         switch (currentCommand)
         {
            case "--mod":
            case "-m":
               options.ModPath = arg;
               break;

            case "--project":
            case "-p":
               options.ProjectName = arg;
               break;

            case "--vanilla":
            case "-v":
               options.BaseMods.Add(arg);
               break;

            case "--bookmark":
            case "-b":
               options.Bookmark = arg;
               break;

            case "--switch-bookmark":
            case "-sb":
               options.SwitchBookmark = arg;
               break;

            // If we hit a value without a flag (or after a bool flag), ignore or log warning
            default:
               ArcLog.WriteLine(CommonLogSource.PRT, LogLevel.INF, $"Ignored argument: {arg}");
               ArcLog.WriteLine(CommonLogSource.PRT,
                                LogLevel.INF,
                                "Valid flags are --headless/-h, --project/-p <name>, --mod/-m <path>, --vanilla/-v <path>, --bookmark/-b <key>, --switch-bookmark/-sb <key>");
               break;
         }
      }

      return options;
   }
}