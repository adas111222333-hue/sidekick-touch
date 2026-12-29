using Xunit;

namespace Sidekick.Common.Platform.Tests;

public class HotkeyConflictsTests
{
    [Fact]
    public void RemembersWhatIsTaken()
    {
        var conflicts = new HotkeyConflicts();
        var changes = 0;
        conflicts.Changed += () => changes++;

        conflicts.Set(["Alt+X", "Alt+G"]);
        conflicts.Set(["Alt+G", "Alt+X"]);

        Assert.True(conflicts.IsTaken("Alt+G"));
        Assert.False(conflicts.IsTaken("Ctrl+D"));
        Assert.False(conflicts.IsTaken(null));
        Assert.Equal(1, changes);

        conflicts.Set([]);

        Assert.False(conflicts.IsTaken("Alt+G"));
        Assert.Equal(2, changes);
    }
}
