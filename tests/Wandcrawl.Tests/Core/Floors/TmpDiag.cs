using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
namespace Wandcrawl.Tests.Core.Floors;
public class TmpDiag
{
    [Fact]
    public void Dump()
    {
        var lines = new List<string>();
        var stats = new Dictionary<string, (int Rooms, int Vents, int Planned, int Props, int Marked)>();
        for (var seed = 1UL; seed <= 30; seed++)
        {
            foreach (var room in new FloorChunks(seed, Content.Base).Structures(2).OfType<MappedRoomScript>())
            {
                var rows = room.Map.Rows();
                var planned = rows.SelectMany(r => r).Where(char.IsAsciiDigit).Sum(d => room.Map.Vents.Count(v => v.Mark == d));
                var marked = rows.SelectMany(r => r).Count(g => g is 'B' or 'S');
                var s = stats.GetValueOrDefault(room.Map.Name);
                stats[room.Map.Name] = (s.Rooms + 1, s.Vents + room.Vents.Count, s.Planned + planned, s.Props + room.Props.Count, s.Marked + marked);
            }
        }
        foreach (var (k, v) in stats) lines.Add($"{k}: rooms={v.Rooms} vents kept {v.Vents}/{v.Planned} props kept {v.Props}/{v.Marked}");
        File.WriteAllLines("C:/Users/Gabriel/AppData/Local/Temp/claude/G--Codebase-Wandcrawl--claude-worktrees-camera-follow-cursor-a56b15/e5567fa1-58ed-42a5-9bac-ec5c64e763e1/scratchpad/diag.txt", lines);
    }
}
