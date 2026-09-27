using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>How a mote of VFX moves and is drawn.</summary>
public enum MoteKind : byte
{
    /// <summary>A bright streak along its flight, falling in an arc and skipping off the ground.</summary>
    Spark,

    /// <summary>A flickering pixel drifting up.</summary>
    Ember,

    /// <summary>A twinkling cross that shrinks away.</summary>
    Glint,

    /// <summary>A dithered puff that swells, rises and thins.</summary>
    Smoke,

    /// <summary>A chip that falls, bounces and settles.</summary>
    Debris,

    /// <summary>A tongue of fire licking upward.</summary>
    Flame,

    /// <summary>A streak flying at its first speed, never slowing, in an arc if thrown up, hotter as it goes: gold or power flowing somewhere.</summary>
    Stream,
}

/// <summary>What a burst draws.</summary>
[Flags]
public enum BurstParts : byte
{
    None = 0,

    /// <summary>A white-hot disc that shrinks as it cools.</summary>
    Core = 1,

    /// <summary>A dithered ring racing outward and thinning.</summary>
    Ring = 2,

    /// <summary>The ring lies on the ground, seen at a slant, instead of standing round the burst.</summary>
    Flat = 4,

    /// <summary>Its light casts shadows.</summary>
    Shadowed = 8,
}

/// <summary>
/// The pool of VFX a scene draws over the lit world: motes (sparks, embers, glints, smoke, debris,
/// flames) and bursts (a core, a ring and a Light Flash). Presentation only: never hashed, never read by
/// a system, with its own random source. A scene steps it on the ticks its world advances and draws it
/// part of the way along the last step between ticks. Every array is made up front, so stepping and
/// drawing allocate nothing, and under load it keeps a budget: a nearly full pool thins what is
/// emitted, a full one drops new motes and its oldest bursts, and only the newest
/// <see cref="MostLights"/> bursts give light.
/// </summary>
public sealed class Effects
{
    /// <summary>Most motes alive at once.</summary>
    public const int Capacity = 2048;

    /// <summary>Most bursts alive at once; a new one past it replaces the oldest.</summary>
    public const int BurstCapacity = 96;

    /// <summary>Most burst lights queued in one frame, the newest first.</summary>
    public const int MostLights = 6;

    /// <summary>Most arcs alive at once; a new one past it replaces the oldest.</summary>
    public const int ArcCapacity = 32;

    private const int Sub = Position.SubCells;

    // The widest a puff of smoke swells, and the most any shape reaches, in Cells.
    private const int MostPuff = 6;
    private const int Reach = 64;

    // Row widths of discs and circles, looked up rather than rooted every row.
    private static readonly byte[] DiscHalves = Halves(disc: true);
    private static readonly byte[] CircleHalves = Halves(disc: false);

    private readonly MoteState[] _motes = new MoteState[Capacity];
    private readonly BurstState[] _bursts = new BurstState[BurstCapacity];
    private readonly ArcState[] _arcs = new ArcState[ArcCapacity];
    private uint _random;

    /// <param name="seed">Seeds its own random source, which no simulation stream shares.</param>
    public Effects(ulong seed) => _random = (uint)(seed ^ (seed >> 32) ^ 0x9E3779B9u) | 1u;

    /// <summary>Motes alive.</summary>
    public int Count { get; private set; }

    /// <summary>Bursts alive.</summary>
    public int Bursts { get; private set; }

    /// <summary>Arcs alive.</summary>
    public int Arcs { get; private set; }

    /// <summary>Motes refused since the pool was made because it was full or thinning.</summary>
    public long Dropped { get; private set; }

    /// <summary>
    /// Adds one mote at world sub-Cell (<paramref name="x"/>, <paramref name="y"/>), <paramref name="rise"/>
    /// sub-Cells above the ground, moving (<paramref name="vx"/>, <paramref name="vy"/>, <paramref name="climb"/>)
    /// sub-Cells per tick (a positive climb rises) for <paramref name="life"/> ticks. False when the pool is full.
    /// </summary>
    public bool Mote(MoteKind kind, EffectLook look, int x, int y, int rise, int vx, int vy, int climb, int life, int size = 1)
    {
        if (Count == Capacity || life <= 0)
        {
            Dropped++;
            return false;
        }

        _motes[Count++] = new MoteState
        {
            X = x,
            Y = y,
            Rise = Math.Max(0, rise),
            Vx = vx,
            Vy = vy,
            Climb = climb,
            Life = (short)Math.Min(life, short.MaxValue),
            Kind = kind,
            Size = (byte)Math.Clamp(size, 1, 8),
            Look = look,
        };
        return true;
    }

    /// <summary>
    /// Throws <paramref name="count"/> motes from (<paramref name="x"/>, <paramref name="y"/>, <paramref name="rise"/>)
    /// in sub-Cells, within <paramref name="spread"/> of <paramref name="angle"/> (both in 1/<see cref="Turns.Whole"/>
    /// of a turn, 0 up the screen; a spread of half a turn or more throws all round), at up to
    /// <paramref name="speed"/> sub-Cells a tick, with up to <paramref name="lift"/> upward, each living
    /// about <paramref name="life"/> ticks. A nearly full pool throws fewer.
    /// </summary>
    public void Spray(MoteKind kind, EffectLook look, int x, int y, int rise, int count, int speed, int angle, int spread, int life, int lift = 0, int size = 1)
    {
        var allowed = Allow(count);
        Dropped += count - allowed;
        for (var i = 0; i < allowed; i++)
        {
            var a = spread >= Turns.Whole / 2 ? Next(Turns.Whole) : angle + Next((2 * spread) + 1) - spread;
            var (s, c) = IntMath.SinCos(a);
            var v = (speed / 3) + Next((speed * 2 / 3) + 1);
            var up = lift > 0 ? (lift / 3) + Next((lift * 2 / 3) + 1) : 0;
            Mote(kind, look, x, y, rise, (int)((long)v * s >> 16), -(int)((long)v * c >> 16), up, (life * 3 / 4) + Next((life / 2) + 1), size);
        }
    }

    /// <summary>
    /// Adds a burst at world sub-Cell (<paramref name="x"/>, <paramref name="y"/>), <paramref name="rise"/> above
    /// the ground, reaching <paramref name="radius"/> Cells over <paramref name="life"/> ticks, its Light Flash
    /// <paramref name="lightRadius"/> Cells round peaking at <paramref name="peak"/>/256 (none at 0).
    /// </summary>
    public void Burst(EffectLook look, int x, int y, int rise, int radius, int life, BurstParts parts, int lightRadius = 0, int peak = 0)
    {
        if (life <= 0)
        {
            return;
        }

        if (Bursts == BurstCapacity)
        {
            Array.Copy(_bursts, 1, _bursts, 0, BurstCapacity - 1);
            Bursts--;
        }

        _bursts[Bursts++] = new BurstState
        {
            X = x,
            Y = y,
            Rise = Math.Max(0, rise),
            Life = (short)Math.Min(life, short.MaxValue),
            // A ring races out a quarter past its radius, and never past the widest circle the tables hold.
            Radius = (byte)Math.Clamp(radius, 1, Reach * 4 / 5),
            LightRadius = (byte)Math.Clamp(lightRadius, 0, LightList.MaxRadius),
            Peak = peak,
            Parts = parts,
            Look = look,
        };
    }

    /// <summary>
    /// An explosion at world Cell (<paramref name="x"/>, <paramref name="y"/>), <paramref name="height"/>
    /// Cells above the ground, reaching <paramref name="radius"/> Cells: a white-hot core, a burst racing
    /// out over the ground under it, sparks and embers thrown up, chips of stone and a rising cloud of
    /// smoke, with a Light Flash that casts shadows, <paramref name="lightRadius"/> Cells round peaking at
    /// <paramref name="peak"/>/256; a negative one scales with the radius, and a peak of 0 is for a caller that lights it itself.
    /// </summary>
    public void Blast(EffectLook look, int x, int y, int height, int radius, int peak = -1, int lightRadius = -1)
    {
        radius = Math.Clamp(radius, 4, 48);
        var (sx, sy, rise) = ((x * Sub) + (Sub / 2), (y * Sub) + (Sub / 2), Math.Max(0, height) * Sub);
        lightRadius = lightRadius < 0 ? Math.Min(LightList.MaxRadius, 20 + (radius * 3 / 2)) : lightRadius;
        Burst(look, sx, sy, rise, radius, 14 + (radius / 2), BurstParts.Core | BurstParts.Ring | BurstParts.Flat | BurstParts.Shadowed, lightRadius, peak < 0 ? 520 + (radius * 6) : peak);
        Spray(MoteKind.Spark, look, sx, sy, rise, 6 + radius, radius * 26, 0, Turns.Whole, 20, lift: radius * 16);
        Spray(MoteKind.Ember, EffectLook.Fire, sx, sy, rise, 3 + (radius / 2), radius * 10, 0, Turns.Whole, 34, lift: radius * 6);
        Spray(MoteKind.Debris, EffectLook.Dust, sx, sy, Sub, 2 + (radius / 3), radius * 14, 0, Turns.Whole, 40, lift: radius * 20, size: 2);
        Spray(MoteKind.Smoke, EffectLook.Smoke, sx, sy, rise, 2 + (radius / 6), radius * 6, 0, Turns.Whole, 46, lift: 50, size: 1 + (radius / 8));
    }

    /// <summary>
    /// A bolt of lightning leaping from world Cell (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>,
    /// <paramref name="y1"/>), <paramref name="height"/> Cells above the ground: a jagged white-hot line with a glow either
    /// side, which flickers into a new shape every tick for <paramref name="life"/> ticks, flashing where it strikes.
    /// </summary>
    public void Arc(EffectLook look, int x0, int y0, int x1, int y1, int height, int life = 8)
    {
        if (Arcs == ArcCapacity)
        {
            Array.Copy(_arcs, 1, _arcs, 0, ArcCapacity - 1);
            Arcs--;
        }

        _arcs[Arcs++] = new ArcState { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Height = Math.Max(0, height), Life = (short)Math.Max(1, life), Seed = (uint)Next(int.MaxValue), Look = look };
        var (sx, sy, rise) = ((x1 * Sub) + (Sub / 2), (y1 * Sub) + (Sub / 2), Math.Max(0, height) * Sub);
        Burst(look, sx, sy, rise, 4, life, BurstParts.Core, 28, 360);
        Spray(MoteKind.Spark, look, sx, sy, rise, 5, 280, 0, Turns.Whole, 10, lift: 90);
    }

    /// <summary>Ages everything by one tick and moves the motes; the spent ones go, in a fixed order.</summary>
    public void Step()
    {
        var arcs = 0;
        for (var i = 0; i < Arcs; i++)
        {
            var a = _arcs[i];
            if (++a.Age < a.Life)
            {
                _arcs[arcs++] = a;
            }
        }

        Arcs = arcs;

        var kept = 0;
        for (var i = 0; i < Count; i++)
        {
            var m = _motes[i];
            if (++m.Age >= m.Life)
            {
                continue;
            }

            Move(ref m);
            _motes[kept++] = m;
        }

        Count = kept;
        kept = 0;
        for (var i = 0; i < Bursts; i++)
        {
            var b = _bursts[i];
            if (++b.Age >= b.Life)
            {
                continue;
            }

            _bursts[kept++] = b;
        }

        Bursts = kept;
    }

    /// <summary>Forgets every mote, burst and arc, as when a Floor is left.</summary>
    public void Clear() => (Count, Bursts, Arcs) = (0, 0, 0);

    /// <summary>Queues the Light Flashes of the newest bursts for a frame <paramref name="blend"/>/<see cref="Motion.Full"/> of the way to the latest tick.</summary>
    public void QueueLights(LightList lights, int blend = Motion.Full)
    {
        var queued = 0;
        for (var i = Bursts - 1; i >= 0 && queued < MostLights; i--)
        {
            ref readonly var b = ref _bursts[i];
            if (b.Peak <= 0 || b.LightRadius == 0)
            {
                continue;
            }

            var (age, life) = (AgeAt(b.Age, blend), (long)b.Life * Motion.Full);
            var strength = LightFlash.Strength(age, life, b.Peak);
            if (strength <= 0)
            {
                continue;
            }

            var (x, y) = (b.X >> Position.SubCellShift, (b.Y - b.Rise) >> Position.SubCellShift);
            var color = LightFlash.Color(age, life, b.Look.Light);
            if ((b.Parts & BurstParts.Shadowed) != 0)
            {
                lights.AddShadowed(x, y, b.LightRadius, color, strength);
            }
            else
            {
                lights.Add(x, y, b.LightRadius, color, strength);
            }

            queued++;
        }
    }

    /// <summary>Draws the smoke, then every burst, then the other motes over <paramref name="target"/>, <paramref name="blend"/>/<see cref="Motion.Full"/> of the way along their last step.</summary>
    public void Draw(Framebuffer target, Camera camera, int blend = Motion.Full)
    {
        blend = Math.Clamp(blend, 0, Motion.Full);
        var back = Motion.Full - blend;
        for (var i = 0; i < Count; i++)
        {
            if (_motes[i].Kind == MoteKind.Smoke)
            {
                DrawMote(target, camera, in _motes[i], back, i);
            }
        }

        for (var i = 0; i < Bursts; i++)
        {
            DrawBurst(target, camera, in _bursts[i], blend);
        }

        for (var i = 0; i < Arcs; i++)
        {
            DrawArc(target, camera, in _arcs[i]);
        }

        for (var i = 0; i < Count; i++)
        {
            if (_motes[i].Kind != MoteKind.Smoke)
            {
                DrawMote(target, camera, in _motes[i], back, i);
            }
        }
    }

    /// <summary>A burst's age in 1/<see cref="Motion.Full"/> ticks, <paramref name="blend"/> of the way to its latest tick.</summary>
    private static long AgeAt(int age, int blend) => Math.Max(0, ((long)age * Motion.Full) - (Motion.Full - blend));

    /// <summary>How fast a <see cref="MoteKind.Stream"/> falls back, in sub-Cells per tick each tick: thrown up at half its flight times this, it lands where it was aimed.</summary>
    public const int StreamFall = 160;

    private static void Move(ref MoteState m)
    {
        var (drag, fall) = m.Kind switch
        {
            MoteKind.Spark => (242, -18),
            MoteKind.Debris => (250, -28),
            MoteKind.Ember => (240, 2),
            MoteKind.Smoke => (232, 1),
            MoteKind.Flame => (226, 7),
            MoteKind.Stream => (256, -StreamFall),
            _ => (200, 0),
        };
        m.X += m.Vx;
        m.Y += m.Vy;
        m.Rise += m.Climb;
        m.Vx = m.Vx * drag / 256;
        m.Vy = m.Vy * drag / 256;
        m.Climb = (m.Kind is MoteKind.Smoke or MoteKind.Ember ? m.Climb * 250 / 256 : m.Climb) + fall;
        if (m.Rise <= 0)
        {
            // Whatever lands skips off the ground, losing most of its speed, and chips settle.
            m.Rise = 0;
            if (m.Climb < 0)
            {
                m.Climb = -m.Climb / 3;
                m.Vx /= 2;
                m.Vy /= 2;
                if (m.Kind == MoteKind.Debris && m.Climb < 24)
                {
                    m.Climb = 0;
                }
            }
        }
    }

    private static void DrawMote(Framebuffer target, Camera camera, in MoteState m, int back, int index)
    {
        var wx = (m.X - (m.Vx * back / Motion.Full)) >> Position.SubCellShift;
        var wy = (m.Y - (m.Vy * back / Motion.Full) - Math.Max(0, m.Rise - (m.Climb * back / Motion.Full))) >> Position.SubCellShift;
        var (x, y) = (camera.ScreenX(wx), camera.ScreenY(wy));
        var t = m.Age * 256 / m.Life;
        var heat = Ramp.Max - (t * Ramp.Max / 256);
        var colors = m.Look.Colors;
        switch (m.Kind)
        {
            case MoteKind.Spark:
                // A streak from where it was a tick ago, its head the hottest.
                var (tx, ty) = (camera.ScreenX((m.X - m.Vx) >> Position.SubCellShift), camera.ScreenY((m.Y - m.Vy - Math.Max(0, m.Rise - m.Climb)) >> Position.SubCellShift));
                if (tx != x || ty != y)
                {
                    target.Line(tx, ty, x, y, colors.At(heat * 3 / 4, wx, wy));
                }

                target.Plot(x, y, colors.At(heat, wx, wy));
                break;
            case MoteKind.Stream:
                // A streak from where it was a tick ago, brightening as it nears the end of its flight.
                var (bx, by) = (camera.ScreenX((m.X - m.Vx) >> Position.SubCellShift), camera.ScreenY((m.Y - m.Vy - m.Rise) >> Position.SubCellShift));
                var hot = (Ramp.Max / 2) + (t * Ramp.Max / 512);
                if (bx != x || by != y)
                {
                    target.Line(bx, by, x, y, colors.At(hot * 2 / 3, wx, wy));
                }

                target.Plot(x, y, colors.At(hot, wx, wy));
                break;
            case MoteKind.Ember:
                // Flickers out now and then as it cools.
                if (t < 140 || ((m.Age + (index * 7)) % 5) != 0)
                {
                    target.Plot(x, y, colors.At(heat, wx, wy));
                }

                break;
            case MoteKind.Glint:
                var arm = (m.Size * (256 - t) / 256) + (t < 64 ? 1 : 0);
                target.Plot(x, y, colors.At(Ramp.Max, wx, wy));
                var edge = colors.At(heat * 3 / 4, wx, wy);
                for (var d = 1; d <= arm; d++)
                {
                    target.Plot(x - d, y, edge);
                    target.Plot(x + d, y, edge);
                    target.Plot(x, y - d, edge);
                    target.Plot(x, y + d, edge);
                }

                break;
            case MoteKind.Smoke:
                // Thickens over its first fifth, then thins away.
                Puff(target, x, y, wx, wy, Math.Min(MostPuff, m.Size + (t * m.Size / 128)), Math.Min(t / 5, 11 * (256 - t) / 256), colors, heat);
                break;
            case MoteKind.Debris:
                var chip = colors.At((Ramp.Max / 2) + (heat / 2), wx, wy);
                target.Plot(x, y, chip);
                if (m.Size > 1)
                {
                    target.Plot(x + 1, y, colors.At(heat / 3, wx, wy));
                }

                break;
            default:
                target.Plot(x, y, colors.At(heat, wx, wy));
                target.Plot(x, y + 1, colors.At(heat * 2 / 3, wx, wy + 1));
                break;
        }
    }

    /// <summary>A dithered puff of <paramref name="radius"/>, <paramref name="density"/> of 16 of its pixels drawn, lit from the top left.</summary>
    private static void Puff(Framebuffer target, int x, int y, int wx, int wy, int radius, int density, Ramp colors, int heat)
    {
        if (density <= 0)
        {
            return;
        }

        var (lit, shade) = (colors.At(Math.Min(Ramp.Max, (heat / 2) + 150), wx, wy), colors.At(heat / 3, wx, wy));
        var top = Math.Max(-radius, -y);
        var bottom = Math.Min(radius, target.Height - 1 - y);
        for (var dy = top; dy <= bottom; dy++)
        {
            var half = HalfWidth(radius, dy);
            var (from, to) = (Math.Max(-half, -x), Math.Min(half, target.Width - 1 - x));
            if (from > to)
            {
                continue;
            }

            // Which of the four columns of the dither repeat this row draws, as bits.
            var drawn = 0;
            for (var k = 0; k < 4; k++)
            {
                drawn |= Bayer.Threshold(k, wy + dy) < density ? 1 << k : 0;
            }

            var row = target.Row(y + dy).Slice(x + from, to - from + 1);
            for (var i = 0; i < row.Length; i++)
            {
                var dx = from + i;
                if ((drawn & (1 << ((wx + dx) & 3))) != 0)
                {
                    row[i] = dx + dy < 0 ? lit : shade;
                }
            }
        }
    }

    private static void DrawBurst(Framebuffer target, Camera camera, in BurstState b, int blend)
    {
        var age = AgeAt(b.Age, blend);
        var t = (int)Math.Min(256, age * 256 / ((long)b.Life * Motion.Full));
        var (wx, wy) = (b.X >> Position.SubCellShift, (b.Y - b.Rise) >> Position.SubCellShift);
        var (x, y) = (camera.ScreenX(wx), camera.ScreenY(wy));
        var colors = b.Look.Colors;
        if ((b.Parts & BurstParts.Ring) != 0)
        {
            // Racing out a quarter past its radius, slowing and thinning as it goes.
            var grown = 65536 - ((256 - t) * (256 - t));
            var reach = b.Radius * 5 * grown / (4 * 65536);
            var flat = (b.Parts & BurstParts.Flat) != 0;
            var (cx, cy) = flat ? (x, camera.ScreenY(b.Y >> Position.SubCellShift)) : (x, y);
            Ring(target, camera, cx, cy, reach, 2 + ((256 - t) / 100), flat, 17 - (t * 13 / 256), colors.At(Ramp.Max - (t / 2), wx, wy), colors.At(Ramp.Max - t, wx, wy));
        }

        if ((b.Parts & BurstParts.Core) != 0 && t < 200)
        {
            var core = Math.Max(1, b.Radius * (200 - t) / 400);
            var hot = t < 40 ? colors[colors.Count - 1] : colors.At(Ramp.Max - (t / 2), wx, wy);
            target.Disc(x, y, core, hot);
            var rim = colors.At(Ramp.Max - 40 - t, wx, wy);
            for (var dy = -core - 1; dy <= core + 1; dy++)
            {
                if ((uint)(y + dy) >= (uint)target.Height)
                {
                    continue;
                }

                var row = target.Row(y + dy);
                var inner = Math.Abs(dy) <= core ? HalfWidth(core, dy) : -1;
                for (var dx = inner + 1; dx <= HalfWidth(core + 1, dy); dx++)
                {
                    Stipple(row, x + dx, y + dy, camera, 9, rim);
                    Stipple(row, x - dx, y + dy, camera, 9, rim);
                }
            }
        }
    }

    /// <summary>
    /// An arc as it flickers at its age: a line zigzagging from end to end, each joint thrown sideways by a hash of its seed
    /// and age, its core the hottest color while it is young, a dimmer glow a pixel either side, and a spur off one joint.
    /// </summary>
    private static void DrawArc(Framebuffer target, Camera camera, in ArcState a)
    {
        var (x0, y0) = (camera.ScreenX(a.X0), camera.ScreenY(a.Y0 - a.Height));
        var (x1, y1) = (camera.ScreenX(a.X1), camera.ScreenY(a.Y1 - a.Height));
        var (dx, dy) = (x1 - x0, y1 - y0);
        var length = Math.Max(1, Math.Max(Math.Abs(dx), Math.Abs(dy)));
        var joints = Math.Clamp(length / 6, 2, 16);
        var t = a.Age * 256 / a.Life;
        var colors = a.Look.Colors;
        var (core, glow) = (t < 96 ? colors[colors.Count - 1] : colors.At(Ramp.Max - (t / 3), x0, y0), colors.At(Ramp.Max - 60 - (t / 2), x0, y0));
        var (px, py) = (x0, y0);
        for (var j = 1; j <= joints; j++)
        {
            // Sideways off the straight line, across it: (-dy, dx) scaled to at most 3 pixels.
            var side = j == joints ? 0 : Jag(a.Seed, (a.Age * 31) + j);
            var (nx, ny) = (x0 + (dx * j / joints) - (dy * side / length), y0 + (dy * j / joints) + (dx * side / length));
            target.Line(px + 1, py, nx + 1, ny, glow);
            target.Line(px, py + 1, nx, ny + 1, glow);
            target.Line(px, py, nx, ny, core);
            if (j == 1 + (int)(a.Seed % (uint)joints) && j < joints)
            {
                var spur = Jag(a.Seed, a.Age + 97);
                target.Line(nx, ny, nx + (spur * 2) - (dy * 4 / length), ny + 3 + (dx * 4 / length), glow);
            }

            (px, py) = (nx, ny);
        }
    }

    /// <summary>A throw of -3 to 3 pixels from a hash of <paramref name="seed"/> and <paramref name="i"/>.</summary>
    private static int Jag(uint seed, int i) => (int)((((seed ^ ((uint)i * 0x9E3779B1u)) * 0x85EBCA6Bu) >> 16) % 7) - 3;

    /// <summary>Half the width of row <paramref name="dy"/> of a disc of <paramref name="radius"/>, as <see cref="Primitives.Disc"/> rounds it; -1 past it.</summary>
    private static int HalfWidth(int radius, int dy) => Math.Abs(dy) > radius ? -1 : DiscHalves[(Math.Min(radius, Reach) * (Reach + 1)) + Math.Abs(dy)];

    /// <summary>A dithered ring on screen <paramref name="width"/> thick inside <paramref name="reach"/>, squashed to a slant when <paramref name="flat"/>, its outer edge the brighter.</summary>
    private static void Ring(Framebuffer target, Camera camera, int x, int y, int reach, int width, bool flat, int density, Rgba32 outer, Rgba32 inner)
    {
        if (reach < 1 || density <= 0)
        {
            return;
        }

        var high = flat ? Math.Max(1, reach * 2 / 3) : reach;
        var hole = Math.Max(0, reach - width);
        for (var dy = -high; dy <= high; dy++)
        {
            var py = y + dy;
            if ((uint)py >= (uint)target.Height)
            {
                continue;
            }

            // Measured as if round, so a flat ring is the round one squashed; each row is two spans.
            var ry = flat ? dy * reach / high : dy;
            var outerHalf = Span(reach, ry);
            var innerHalf = Math.Abs(ry) < hole ? Span(hole, ry) + 1 : 0;
            var edgeHalf = Math.Abs(ry) < reach - 1 ? Span(reach - 1, ry) : -1;
            var row = target.Row(py);
            for (var dx = innerHalf; dx <= outerHalf; dx++)
            {
                var color = dx > edgeHalf ? outer : inner;
                Stipple(row, x + dx, py, camera, density, color);
                if (dx > 0)
                {
                    Stipple(row, x - dx, py, camera, density, color);
                }
            }
        }
    }

    /// <summary>How far a row <paramref name="dy"/> from the middle of a circle of <paramref name="radius"/> reaches either side; -1 past it.</summary>
    private static int Span(int radius, int dy) => Math.Abs(dy) > radius ? -1 : CircleHalves[(Math.Min(radius, Reach) * (Reach + 1)) + Math.Abs(dy)];

    /// <summary>For every radius to <see cref="Reach"/> and row out from the middle, how far a disc (rounded as <see cref="Primitives.Disc"/> rounds it) or an exact circle reaches.</summary>
    private static byte[] Halves(bool disc)
    {
        var halves = new byte[(Reach + 1) * (Reach + 1)];
        for (var r = 0; r <= Reach; r++)
        {
            for (var dy = 0; dy <= r; dy++)
            {
                halves[(r * (Reach + 1)) + dy] = (byte)IntMath.Sqrt((r * r) - (dy * dy) + (disc ? r * 4 / 5 : 0));
            }
        }

        return halves;
    }

    /// <summary>Plots screen pixel (x, y) of <paramref name="row"/> where the dither of its world Cell falls under <paramref name="density"/> of 16.</summary>
    private static void Stipple(Span<Rgba32> row, int x, int y, Camera camera, int density, Rgba32 color)
    {
        if ((uint)x < (uint)row.Length && Bayer.Threshold(x + camera.Left, y + camera.Top) < density)
        {
            row[x] = color;
        }
    }

    /// <summary>How many of <paramref name="wanted"/> motes to emit: all while the pool has room, fewer as its last quarter fills.</summary>
    private int Allow(int wanted)
    {
        const int Thin = Capacity * 3 / 4;
        return Count <= Thin ? wanted : wanted * (Capacity - Count) / (Capacity - Thin);
    }

    /// <summary>A number in [0, <paramref name="n"/>) from the pool's own xorshift source; 0 when n is not positive.</summary>
    private int Next(int n)
    {
        _random ^= _random << 13;
        _random ^= _random >> 17;
        _random ^= _random << 5;
        return n <= 0 ? 0 : (int)(_random % (uint)n);
    }

    private struct MoteState
    {
        public int X;
        public int Y;
        public int Rise;
        public int Vx;
        public int Vy;
        public int Climb;
        public short Age;
        public short Life;
        public MoteKind Kind;
        public byte Size;
        public EffectLook Look;
    }

    private struct ArcState
    {
        public int X0;
        public int Y0;
        public int X1;
        public int Y1;
        public int Height;
        public short Age;
        public short Life;
        public uint Seed;
        public EffectLook Look;
    }

    private struct BurstState
    {
        public int X;
        public int Y;
        public int Rise;
        public short Age;
        public short Life;
        public byte Radius;
        public byte LightRadius;
        public BurstParts Parts;
        public int Peak;
        public EffectLook Look;
    }
}
