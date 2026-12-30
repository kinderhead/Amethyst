namespace Geode
{
    public interface IUsingsHolder
    {
        List<(string Name, int StartLine)> Usings { get; }
    }
}