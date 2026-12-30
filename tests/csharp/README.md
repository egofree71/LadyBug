# C# unit tests

Run from the LadyBug repository root:

```powershell
dotnet test .\tests\csharp\LadyBug.Tests.csproj
```

Requirements: .NET 8 SDK and access to NuGet for the first package restore.
Godot and MAME are not required for this first test project.

The project links the original, Godot-independent C# source files from
`scripts/gameplay/enemies/`. It does not contain a copied implementation or
test-specific branches in production classes. These tests compile those
classes separately rather than referencing the Godot game assembly.

The initial tests check reset behavior, independence of instances, and generic
timer properties under controlled synthetic inputs. They do not validate
enemy positions or compare an emulator recording against the game.

The game project excludes C# files under `tests/` from its compilation so
the test project and its generated sources remain separate. A `.gdignore` file
also keeps the test directory out of Godot's resource scan.

Do not commit `bin/`, `obj/` or `TestResults/`.

The project has not been compiled in the package-preparation environment,
which lacks the .NET SDK. Run the command above before committing.
