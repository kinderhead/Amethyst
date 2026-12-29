using Datapack.Net.Utils;

namespace Geode
{
    public interface IGenericSymbol
    {
        string Name { get; }
        LocationRange Location { get; }
        IValue Value { get; }
    }

    public record GlobalSymbol(NamespacedID ID, LocationRange Location, IValue Value) : IGenericSymbol
    {
        public string Name => Location.ToString();
    }
}