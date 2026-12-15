#region

using System.Text;
using Arcanum.Core.CoreSystems.Common;
using Arcanum.Core.CoreSystems.SavingSystem.Util;

#endregion

namespace Arcanum.Core.CoreSystems.SavingSystem.AGS.Setup;

public abstract class SetupFileWriter
{
   public readonly Type[] ContainedTypes;
   public readonly string FileName;
   public virtual Encoding FileEncoding => new UTF8Encoding(true);

   public string FullPath => Path.Combine([FileManager.ModDataSpace.FullPath, .. BookmarkManager.ActiveSetupLocalPath, FileName]);

   protected SetupFileWriter(Type[] containedTypes, string fileName)
   {
      ContainedTypes = containedTypes;
      FileName = fileName;
   }

   public abstract IndentedStringBuilder WriteFile();
}