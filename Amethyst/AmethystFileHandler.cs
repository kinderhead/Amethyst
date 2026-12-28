using Geode;

namespace Amethyst
{
    public class AmethystFileHandler(string coreLibPath) : IFileHandler
    {
        public readonly string CoreLibPath = coreLibPath;

        // ReSharper disable once InconsistentNaming
        protected readonly Dictionary<string, CompilerFile> files = [];
        public IReadOnlyDictionary<string, CompilerFile> Files => files;

        public string GetFile(string path)
        {
            if (Files.TryGetValue(path, out var file)) return file.Contents;

            var contents = File.ReadAllText(path);
            files[path] = new(contents, false);
            return contents;
        }

        public string PathToMap(string path) =>
            // Includes a slash probably
            path.StartsWith(CoreLibPath) ? $"@std{path[CoreLibPath.Length..]}" : path;

        public string MapToPath(string mappedPath) => mappedPath.StartsWith("@std") ? Path.Combine(CoreLibPath, mappedPath["@std".Length..]) : mappedPath;

        public void LoadFile(string path, bool export) => LoadFile(path, File.ReadAllText(path), export);
        public virtual void LoadFile(string path, string file, bool export) => files[path] = new(file, export);
    }
}