using Xunit;

namespace LadyBug.Tests.Mame;

/// <summary>
/// Compares measured arcade/C# differences with the documented ones.
/// </summary>
/// <remarks>
/// A test fails when a difference appears (regression) and also when a documented
/// one disappears (fidelity fix), so known-divergences.txt always describes the
/// current engine. See doc/enemy_movement_mame_divergences.md.
/// </remarks>
internal static class DivergenceBaseline
{
    public static void Verify(string section, IEnumerable<string> measured)
    {
        string[] actual = measured.ToArray();
        string[] known = ReadSection(section);
        string[] added = actual.Except(known).ToArray();
        string[] resolved = known.Except(actual).ToArray();

        Assert.True(added.Length == 0 && resolved.Length == 0,
            $"[{section}] differs from Mame/known-divergences.txt." +
            Format("New: regression, or changed behavior", added) +
            Format("No longer observed: remove if this fix is intended", resolved));
    }

    private static string[] ReadSection(string section) =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Mame", "known-divergences.txt"))
            .Select(line => line.Trim())
            .SkipWhile(line => line != $"[{section}]").Skip(1)
            .TakeWhile(line => !line.StartsWith('['))
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToArray();

    private static string Format(string title, string[] lines) => lines.Length == 0
        ? string.Empty
        : $"{System.Environment.NewLine}{title} ({lines.Length}):{System.Environment.NewLine}" +
          string.Join(System.Environment.NewLine, lines);
}
