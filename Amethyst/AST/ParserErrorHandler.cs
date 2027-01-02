using Antlr4.Runtime;
using Geode;
using Spectre.Console;

namespace Amethyst.AST
{
    public class ParserErrorHandler(string path, string file, Visitor visitor) : BaseErrorListener, IAntlrErrorListener<int>, IFileHandler
    {
        public readonly string File = file;
        public readonly string Path = path;
        public readonly Visitor Visitor = visitor;
        public bool Errored { get; private set; }

        public void SyntaxError(TextWriter output, IRecognizer recognizer, int offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e) =>
            ThrowError(line, charPositionInLine, offendingSymbol, msg);

        public string GetFile(string path) => path == Path ? File : throw new FileNotFoundException(path);
        public string MapToPath(string mappedPath) => mappedPath;
        public string PathToMap(string path) => path;

        public override void SyntaxError(TextWriter output, IRecognizer recognizer, IToken offendingSymbol, int line, int charPositionInLine, string msg, RecognitionException e) =>
            ThrowError(line, charPositionInLine, offendingSymbol.Text.Length, msg);

        private void ThrowError(int line, int charPositionInLine, int length, string msg)
        {
            Errored = true;

            try
            {
                var loc = Visitor.LocOffset(new Location(Path, line, charPositionInLine + 1));
                var error = new SyntaxError(msg);
                error.Bind(new(loc, loc with { Column = loc.Column + length - 1 }));
                Visitor.Compiler.Errors.Add(error);

                Console.Out.Flush(); // Weird
            }
            catch (Exception e)
            {
                AnsiConsole.MarkupLine($"[red]Error displaying error: {e.Message}[/]");
            }
        }
    }
}