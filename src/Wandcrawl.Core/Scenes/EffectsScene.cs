using System.Globalization;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The VFX side by side, as the materials scene shows the Materials: a pen for every Projectile Spell,
/// cast from the left and flying across to hit the right, exploding or arcing on there if it does, one for every Modifier
/// that changes a Projectile, but no stronger form of one, on the first of them, one for the death of every Enemy Kind, a Shot flying across to splash on the right, a Lob
/// arcing over to where it lands, and one each for a body catching fire and one put out. Each pen plays again every <see cref="Period"/> ticks, through the same views the
/// game draws with, over flagstone in the dungeon's dark. Tick Input is ignored; its seed and tick are its state.
/// </summary>
public sealed class EffectsScene : IScene, IDisposable
{
    public const string Name = "effects";

    /// <summary>Ticks between two plays of a pen.</summary>
    public const int Period = 60;

    private const int Columns = 6;
    private const int Inset = 14;
    private const int Sub = Position.SubCells;
    private const int East = Turns.Whole / 4;

    private static readonly Rgba32 PenEdge = new(40, 34, 52);

    private readonly MaterialLayer _layer;
    private readonly WorldRenderer _renderer;
    private readonly Effects _effects;
    private readonly WandView _wand;
    private readonly EnemyView _enemies;
    private readonly List<Pen> _pens = [];
    private readonly ulong _seed;
    private long _ticks;

    public EffectsScene(ulong seed, Content content, SpriteAtlas? atlas = null)
    {
        atlas ??= PlaceholderAtlas.Create();
        _seed = seed;
        _layer = new MaterialLayer(seed, source: new Flagstones());
        _layer.SetFocus(Framebuffer.WorldWidth / 2, Framebuffer.WorldHeight / 2);
        _renderer = new WorldRenderer(atlas) { AmbientLight = RoomKind.Dungeon, Weather = Weather.Clear };
        _effects = new Effects(seed);
        _wand = new WandView(atlas, content.Spells, _effects);
        _enemies = new EnemyView(atlas, content.Enemies, _effects);

        var spells = content.Spells;
        var flying = spells.Handles.Where(s => spells[s].Kind == SpellKind.Projectile).ToList();
        foreach (var spell in flying)
        {
            AddFlight(spells[spell].Name, spell, spells[spell].Projectile);
        }

        if (flying.Count > 0)
        {
            var first = flying[0];
            foreach (var modifier in spells.All.Where(s => s.Kind == SpellKind.Modifier && s.Family is null && (s.Modify is not null || s.Trigger)))
            {
                var stats = spells[first].Projectile;
                AddFlight(modifier.Name, first, modifier.Modify?.Invoke(stats, 1) ?? stats, modifier.Trigger);
            }
        }

        foreach (var id in content.Enemies.Handles)
        {
            Add(content.Enemies[id].Id.Key.ToUpperInvariant() + " SLAIN", (x, y, t) =>
            {
                if (t == 8)
                {
                    _enemies.Body(BodyEvent.Slain, x, y, id);
                }
            });
        }

        AddShot();
        AddLob();
        Add("CAUGHT FIRE", (x, y, t) =>
        {
            if (t == 8)
            {
                _enemies.Body(BodyEvent.Ignited, x, y, null);
            }
        });
        Add("PUT OUT", (x, y, t) =>
        {
            if (t == 8)
            {
                _enemies.Body(BodyEvent.Quenched, x, y, null);
            }
        });

        // In as many rows as the pens need, so a new Spell or Enemy Kind never pushes one out of the view.
        var rows = (_pens.Count + Columns - 1) / Columns;
        var (wide, high) = (Framebuffer.WorldWidth / Columns, Framebuffer.WorldHeight / rows);
        for (var i = 0; i < _pens.Count; i++)
        {
            var (column, row) = (i % Columns, i / Columns);
            _pens[i] = _pens[i] with { Box = new Generation.Box(column * wide, row * high, ((column + 1) * wide) - 1, ((row + 1) * high) - 1) };
        }
    }

    /// <summary>The rectangle of the view each pen plays in, in order.</summary>
    internal IEnumerable<Generation.Box> Pens => _pens.Select(p => p.Box);

    public void Step(long tick, in TickInput input)
    {
        _effects.Step();
        var t = (int)(_ticks % Period);
        for (var i = 0; i < _pens.Count; i++)
        {
            var (x, y) = _pens[i].Box.Center;
            _pens[i].Play(x, y, t);
        }

        _ticks++;
    }

    public void Render(Framebuffer target)
    {
        var camera = new Camera(0, 0);
        _renderer.Begin(target, camera, _layer);
        foreach (var pen in _pens)
        {
            if (pen.Flight is { } p)
            {
                _wand.QueueProjectile(_renderer, in p, pen.At.X, pen.At.Y);
            }

            if (pen.Shot)
            {
                _enemies.QueueShot(_renderer, pen.At.X, pen.At.Y);
            }

            if (pen.Lob is { } lob)
            {
                _enemies.QueueLob(_renderer, pen.At.X, pen.At.Y, lob.Height);
            }
        }

        _effects.QueueLights(_renderer.Lights);
        _renderer.Render(target, camera, _layer);
        _effects.Draw(target, camera);
        foreach (var pen in _pens)
        {
            if (pen.Lob is { } lob)
            {
                EnemyView.Landing(target, camera, in lob, _ticks);
            }

            var box = pen.Box;
            UiDraw.Frame(target, box.Left, box.Top, box.Width, box.Height, PenEdge);
            // A label too long for its pen wraps upward from the bottom.
            var lines = UiDraw.Wrap(pen.Label, box.Width - 5);
            for (var i = 0; i < lines.Count; i++)
            {
                UiDraw.Text(target, lines[i], box.Left + 4, box.Bottom - 8 - ((lines.Count - 1 - i) * (TinyFont.Height + 2)), UiDraw.Faint);
            }
        }
    }

    /// <summary>Hashes the seed, which seeds the VFX's own random source, and the tick.</summary>
    public void HashState(Determinism.StateHasher hasher)
    {
        hasher.Add(_seed);
        hasher.Add(_ticks);
    }

    public void DumpState(TextWriter writer) =>
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"effects: ticks={_ticks} pens={_pens.Count}"));

    public void Dispose() => _layer.Dispose();

    /// <summary>
    /// A pen where a Projectile of <paramref name="spell"/> with <paramref name="stats"/> is cast from the left, flies across trailing its motes,
    /// skips off the air halfway if it bounces, and hits the right, releasing a Payload there when <paramref name="released"/>, exploding when it
    /// carries a Blast and arcing back up the pen when it chains.
    /// </summary>
    private void AddFlight(string label, SpellId spell, ProjectileStats stats, bool released = false)
    {
        var index = _pens.Count;
        Add(label, (x, y, t) =>
        {
            var pen = _pens[index];
            var (from, to) = (pen.Box.Left + Inset, pen.Box.Right - Inset);
            var ground = y + 12;
            var ticks = Math.Max(1, (to - from) * Sub / Math.Max(1, stats.Speed));
            var at = Position.FromCells(from, ground) with { X = (from * Sub) + (Math.Min(t, ticks) * stats.Speed) };
            if (t == 0)
            {
                _wand.Cast(new CastResult([new CastProjectile(spell, stats, 0, null)], 0, false, 0), Position.FromCells(from, ground), East);
            }

            if (t < ticks)
            {
                var flight = new Projectile(spell, stats, stats.Speed, 0, t, null);
                _wand.Trail(in flight, at, t);
                if (stats.Bounces > 0 && t == ticks / 2)
                {
                    _wand.Hit(new Impact(ImpactKind.Bounce, spell, at.CellX, ground));
                }

                _pens[index] = pen with { Flight = flight, At = (at.CellX, at.CellY) };
                return;
            }

            if (t == ticks)
            {
                _wand.Hit(new Impact(ImpactKind.Wall, spell, to, ground, Released: released));
                if (stats.Blast > 0)
                {
                    _wand.Hit(new Impact(ImpactKind.Blast, spell, to, ground, Radius: Math.Min(ProjectileSystem.MostBlast, stats.Grown(stats.Blast))));
                }

                if (stats.Chains > 0)
                {
                    _wand.Hit(new Impact(ImpactKind.Arc, spell, to - 30, ground - 20, FromX: to, FromY: ground));
                }
            }

            _pens[index] = pen with { Flight = null };
        });
    }

    /// <summary>A pen where a Shot flies from the left across to splash on the right.</summary>
    private void AddShot()
    {
        const int Speed = 2 * Sub;
        var index = _pens.Count;
        Add("SHOT", (x, y, t) =>
        {
            var pen = _pens[index];
            var (from, to) = (pen.Box.Left + Inset, pen.Box.Right - Inset);
            var ticks = (to - from) * Sub / Speed;
            if (t < ticks)
            {
                _pens[index] = pen with { Shot = true, At = (from + (t * Speed / Sub), y + 12) };
                return;
            }

            if (t == ticks)
            {
                _enemies.Splash(ShotEnd.Wall, to, y + 12);
            }

            _pens[index] = pen with { Shot = false };
        });
    }

    /// <summary>A pen where a Lob arcs from the left over to where it lands on the right, its landing ring closing in under it.</summary>
    private void AddLob()
    {
        const int Flight = 48;
        var index = _pens.Count;
        Add("LOB", (x, y, t) =>
        {
            var pen = _pens[index];
            var (from, to, ground) = (pen.Box.Left + Inset, pen.Box.Right - Inset, pen.Box.Bottom - 16);
            if (t < Flight)
            {
                var lob = new Lob(to * Sub, ground * Sub, Flight, MaterialId.Oil, 0, 0) { Age = t };
                _pens[index] = pen with { Lob = lob, At = (from + ((to - from) * t / Flight), ground) };
                return;
            }

            _pens[index] = pen with { Lob = null };
        });
    }

    private void Add(string label, Action<int, int, int> play)
    {
        _pens.Add(new Pen(label, default, play));
    }

    /// <summary>One pen: its label, its rectangle of the view, what it plays at each tick of a period from its middle, and the Projectile, Shot or Lob flying in it now, if any.</summary>
    private sealed record Pen(string Label, Generation.Box Box, Action<int, int, int> Play)
    {
        public Projectile? Flight { get; init; }

        public bool Shot { get; init; }

        public Lob? Lob { get; init; }

        public (int X, int Y) At { get; init; }
    }

    /// <summary>Flat flagstone everywhere.</summary>
    private sealed class Flagstones : IChunkSource
    {
        public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells) => cells.Fill(Cell.Bare(MaterialId.Flagstone, FloorPlan.FloorHeight));
    }
}
