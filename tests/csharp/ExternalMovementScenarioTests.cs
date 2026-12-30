using LadyBug.Tests.External;
using Xunit;
using Xunit.Abstractions;

namespace LadyBug.Tests;

// A visible skip is preferable to a test that passes while checking no traces.
// The project already copies Fixtures/**/*.json into its output directory.
public sealed class ExternalScenariosFactAttribute : FactAttribute
{
    public ExternalScenariosFactAttribute()
    {
        if (ExternalMovementScenarioTests.FixtureDirectories().Length == 0)
            Skip = "No independently aligned external movement scenarios have been supplied.";
    }
}

[Collection("Enemy simulation")]
public sealed class ExternalMovementScenarioTests(ITestOutputHelper output)
{
    private static string AssemblyDirectory =>
        Path.GetDirectoryName(typeof(ExternalMovementScenarioTests).Assembly.Location)!;

    internal static string[] FixtureDirectories()
    {
        string root = Path.Combine(AssemblyDirectory, "Fixtures", "External");
        return Directory.Exists(root)
            ? Directory.GetDirectories(root)
                .Where(p => File.Exists(Path.Combine(p, "scenario.json")) ||
                            File.Exists(Path.Combine(p, "expected.json")))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();
    }

    [ExternalScenariosFact]
    public void AllExternalReferencesMatchMovement()
    {
        string[] fixtures = FixtureDirectories();
        Assert.NotEmpty(fixtures);
        string results = Path.Combine(AssemblyDirectory, "ExternalMovementResults");
        Directory.CreateDirectory(results);
        var failures = new List<string>();

        // Try every directory, even if another scenario diverges.
        foreach (string directory in fixtures)
        {
            string name = Path.GetFileName(directory);
            string actualPath = Path.Combine(results, name + ".actual.json");
            try
            {
                File.Delete(actualPath); // Never leave a stale diagnostic looking current.
                var scenario = ScenarioFiles.Read<MovementScenario>(Path.Combine(directory, "scenario.json"));
                MovementScenarioRunner.Validate(scenario);
                var expected = ScenarioFiles.Read<PositionFrame[]>(Path.Combine(directory, "expected.json"));
                PositionComparison.Validate(expected, scenario.Steps.Length + 1, $"{name} reference");

                PositionFrame[] actual = MovementScenarioRunner.Run(scenario);
                ScenarioFiles.WriteActual(actualPath, actual);
                var comparison = PositionComparison.Compare(expected, actual);
                string summary = $"{name}: {comparison.MatchingPositions}/{comparison.ComparedPositions} active " +
                    $"positions after updates match; {comparison.ActivityDifferences} activity differences; " +
                    $"{comparison.PositionDifferences} position differences.";
                output.WriteLine(summary);
                if (!comparison.Matches)
                    failures.Add(summary + Environment.NewLine +
                        (comparison.FirstDifference ?? "No active movement updates could be compared.") +
                        Environment.NewLine + $"Actual output: {actualPath}");
            }
            catch (Exception ex)
            {
                failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        if (failures.Count > 0)
            throw new Xunit.Sdk.XunitException(string.Join(Environment.NewLine + Environment.NewLine, failures));
    }
}
