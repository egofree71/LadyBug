# C# unit and regression tests

Run from the LadyBug repository root:

```powershell
dotnet test .\tests\csharp\LadyBug.Tests.csproj
dotnet build .\LadyBug.csproj
```

Requirements: .NET 8 SDK, the game project's Godot .NET SDK dependencies and
access to NuGet for package restore. The tests should not need to launch Godot
or MAME.

The test project now references the actual LadyBug assembly rather than linking
individual source files. The original speed and timer tests remain in place.

`EnemyMovementAi` accepts an `IEnemyMovementEnvironment` dependency describing
the three geometry/collision queries it already used. The production `Level`
implements the interface using its existing methods. No movement rules have
changed and there are no testing branches in production code.

The movement tests use a controlled, synthetic one-cell environment. The
`Fixtures/open-movement.json` component fixture checks a short sequence of
positions after individual movement calls. It is not a level/runtime fixture:
the full-runtime format in `tests/fixtures/` has a different boundary and is
still a draft. Expected results are never applied to the enemy during the test.

Other component tests verify that inactive movement and a blocked decision do
not cause displacement. No emulator data or game map is used.

The game project excludes C# files under `tests/` from its compilation so
the test project and its generated sources remain separate. A `.gdignore` file
also keeps the test directory out of Godot's resource scan.

Do not commit `bin/`, `obj/` or `TestResults/`.

The package-preparation environment lacks the .NET SDK. Verify both commands
above before committing; the new project-reference configuration has not yet
been compiled or run there.
