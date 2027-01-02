using EmmyLua.LanguageServer.Framework.Protocol.Model;

namespace Amethyst.LSP
{
    public class LSPFileHandler(string coreLibPath, string root) : AmethystFileHandler(coreLibPath)
    {
        private readonly HashSet<string> openFiles = [];
        public readonly string ShardRoot = root;

        public void Open(DocumentUri document) => openFiles.Add(UriToPath(document));
        public void Close(DocumentUri document) => openFiles.Remove(UriToPath(document));

        public void Update(DocumentUri document, string contents)
        {
            var path = UriToPath(document);
            if (files.TryGetValue(path, out var ret))
            {
                ret.Contents = contents;
                files[path] = ret;
            }
            // else if (!path.StartsWith("..")) LoadFile(path, contents, true);
        }

        public void Prepare()
        {
            // ToArray so that the enumerable is resolved before deletion
            foreach (var i in files.Keys.Where(i => !openFiles.Contains(i)).ToArray())
            {
                files.Remove(i);
            }
        }

        public string UriToPath(DocumentUri document) => Path.GetRelativePath(ShardRoot, document.FileSystemPath);
        public DocumentUri PathToUri(string path) => new(new(Path.GetFullPath(Path.Join(ShardRoot, path))));

        public override void LoadFile(string path, string file, bool export)
        {
            if (files.TryGetValue(path, out var ret))
            {
                ret.Export = export;
                files[path] = ret;
            }
            else files[path] = new(file, export);
        }
    }
}