#region

using System.Text;
using Arcanum.API.UtilServices.Search;
using Arcanum.Core.CoreSystems.Parsing.ParsingMaster;
using Arcanum.Core.CoreSystems.SavingSystem.Util.InformationStructs;
using Arcanum.Core.GameObjects.BaseTypes;

#endregion

namespace Arcanum.Core.CoreSystems.SavingSystem.Util;

public class FileDescriptor : IEmpty<FileDescriptor>, ISearchable
{
   public string Name => FileType.TypeName;
   public string[] LocalPath { get; private set; }
   public readonly FileTypeInformation FileType;
   public FileLoadingService[] LoadingService { get; }
   private List<Eu5FileObj> _files = [];
   public bool AllowMultipleFiles { get; init; } = true;
   public Encoding FileEncoding { get; }
   private readonly string[]? _definedPaths;

   public bool HasLoadedFiles => _files.Count > 0;

   public List<Eu5FileObj> Files
   {
      get
      {
         if (_files.Count == 0)
         {
            if (_definedPaths != null)
               foreach (var dp in _definedPaths)
                  _files.Add(FileManager.GetGameOrModFileObj(dp, this));
            else
               CalculateFiles();
         }

         return _files;
      }
      private set => _files = value;
   }

   public FileDescriptor(string[] localPath,
                         FileTypeInformation fileType,
                         FileLoadingService[] loadingService,
                         bool isMultithreadable,
                         Encoding? fileEncoding = null)
   {
      foreach (var fileLoadingService in loadingService)
         fileLoadingService.Descriptor = this;

      LocalPath = localPath;
      FileType = fileType;
      LoadingService = loadingService;
      IsMultithreadable = isMultithreadable;
      FileEncoding = fileEncoding ?? Encoding.UTF8;

      // We assume that if the last part of the path contains a dot, it's a file name.
      if (LocalPath.Length > 1 && LocalPath[^1].Contains('.'))
         AllowMultipleFiles = false;
   }

   public FileDescriptor(string[] localPath,
                         FileTypeInformation fileType,
                         FileLoadingService[] loadingService,
                         bool isMultithreadable,
                         List<string> fileNames,
                         Encoding? encoding = null) : this(localPath, fileType, loadingService, isMultithreadable, encoding)
   {
      _definedPaths = fileNames.ToArray();
   }

   public void CalculateFiles()
   {
      Files = FileManager.GetAllFileInfosForDirectory(this);
   }

   public void SetPathFileName(string newFileName)
   {
      if (string.IsNullOrWhiteSpace(newFileName))
         throw new ArgumentException("File name cannot be null or empty.", nameof(newFileName));

      LocalPath[^1] = newFileName;
      Files = FileManager.GetAllFileInfosForDirectory(this);
   }

   public void SetLocalPath(string[] newLocalPath)
   {
      ArgumentNullException.ThrowIfNull(newLocalPath);
      if (newLocalPath.Length == 0)
         throw new ArgumentException("Local path cannot be empty.", nameof(newLocalPath));

      LocalPath = newLocalPath;
      Reset();
   }

   public string FilePath => Path.Combine(LocalPath);
   public bool IsMultithreadable { get; }
   public static FileDescriptor Empty { get; } = new([],
                                                     FileTypeInformation.Default,
                                                     [],
                                                     false);

   public override string ToString() => $"FileDescriptor: {FilePath}";

   public override bool Equals(object? obj)
   {
      if (obj is not FileDescriptor other)
         return false;

      return FilePath == other.FilePath;
   }

   public override int GetHashCode()
   {
      return FilePath.GetHashCode();
   }

   public string GetNamespace => "Backend.FileDescriptor";
   public string ResultName => Name;
   public List<string> SearchTerms => [Name];

   public void OnSearchSelected()
   {
      throw new NotImplementedException();
   }

   public ISearchResult VisualRepresentation => new SearchResultItem(null, ResultName, GetNamespace);
   public Enum SearchCategory => IQueastorSearchSettings.DefaultCategories.AbstractObjects;

   public void Reset()
   {
      _files = [];
   }
}