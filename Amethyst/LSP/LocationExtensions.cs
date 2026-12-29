using EmmyLua.LanguageServer.Framework.Protocol.Model;
using Geode;
using Location = Geode.Location;

namespace Amethyst.LSP
{
    public static class LocationExtensions
    {
        extension(LocationRange range)
        {
            public DocumentRange ToLSP() => new(range.Start.ToLSP(), range.End.ToLSP() with { Character = range.End.Column });
        }

        extension(Location loc)
        {
            public Position ToLSP() => new(loc.Line - 1, loc.Column - 1);
        }

        extension(Position pos)
        {
            public Location ToGeode(string file = "") => new(file, pos.Line + 1, pos.Character + 1);
        }
    }
}