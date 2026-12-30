using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

const int W = 1280, H = 720;
const bool TestMode = false;              // N skips a stage. Set false for the event.
const float BossMax = 7000;

InitWindow(W, H, "King of the Dark");
SetTargetFPS(60);
var rng = new Random();
var zombies = new List<Zombie>();
var shots = new List<Shot>();
var fx = new List<(Vector3 A, Vector3 B, float Life, Color C)>();

// name, info, delay, damage, spread, pellets, ammo, projectile speed, splash, kick
var pistol = new Gun("Pistol", "Sidearm", .28f, 34, .008f, 1, 12, 0, 0, .025f);
Gun[][] choices =
{
    new[] { new Gun("Shotgun", "8 pellets, close range", .5f, 5, .07f, 8, 6, 0, 0, .09f),
            new Gun("SMG", "Fast, sprays", .08f, 16, .03f, 1, 35, 0, 0, .012f) },
    new[] { new Gun("Rifle", "Accurate automatic", .13f, 34, .008f, 1, 30, 0, 0, .022f),
            new Gun("Crossbow", "Piercing bolts", .45f, 40, 0, 1, 8, 45, 0, .04f) },
    new[] { new Gun("Minigun", "Never stops", .05f, 17, .035f, 1, 150, 0, 0, .006f),
            new Gun("Grenade Launcher", "Arcing explosives", .6f, 75, 0, 1, 8, 22, 4, .08f) },
    new[] { new Gun("Plasma Cannon", "Exploding plasma", .35f, 70, 0, 1, 25, 30, 2.5f, .04f),
            new Gun("Light Blade", "Piercing energy waves", .3f, 60, 0, 1, 99, 35, 0, .02f) }
};

var state = Screen.Start;
var gun = pistol;
int level = 1, kills = 0, score = 0, ammo = 12, phase = 0;
float hp = 100, time = 0, t = 0, clock = 0, cool = 0, reload = 0, spawn = 0, hurt = 0, kick = 0;
float yaw = 0, pitch = 0, jump = 0, jumpSpeed = 0;
Vector3 pos = default, boss = default, dash = default;
float bossHp = BossMax, phaseTime = 0, cast = 0, wave = -1;
Vector3 waveCenter = default;
bool struck = false;
float aim = 0, equip = 0, spin = 0, marker = 0, bob = 0, buff = 0;
var stains = new List<Vector3>();

// dash, potions, leaderboard
float[] tap = { -1, -1, -1, -1 };
float dodgeTime = 0, dodgeCool = 0;
Vector3 dodgeDir = default;
Vector3[] potions = { new(-10, 0, -10), new(10, 0, -10), new(-10, 0, 10), new(10, 0, 10) };
float[] potionWait = new float[4];
const string BoardFile = "leaderboard.txt";
string player = "";
bool skipped = false;
var board = new List<(string Name, int Score)>();
if (File.Exists(BoardFile))
    foreach (var row in File.ReadAllLines(BoardFile))
    {
        var cut = row.Split('|');
        if (cut.Length == 2 && int.TryParse(cut[1], out var points)) board.Add((cut[0], points));
    }

Vector3 Eye() => pos + new Vector3(0, 1.7f + jump, 0);
Vector3 Forward() => new(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), -MathF.Cos(yaw) * MathF.Cos(pitch));
Vector3 Flat(Vector3 v) { v.Y = 0; return v.LengthSquared() < .001f ? Vector3.UnitZ : Vector3.Normalize(v); }
Camera3D Cam() => new(Eye() + new Vector3(0, MathF.Sin(bob) * .05f, 0), Eye() + new Vector3(0, MathF.Sin(bob) * .05f, 0) + Forward(), Vector3.UnitY, 70 - 22 * aim, CameraProjection.Perspective);
void Change(Screen s) { state = s; t = 0; }

// keeps each name's best score
void SaveScore()
{
    int i = board.FindIndex(e => e.Name.Equals(player, StringComparison.OrdinalIgnoreCase));
    if (i < 0) board.Add((player, score));
    else if (score > board[i].Score) board[i] = (board[i].Name, score);
    board.Sort((a, b) => b.Score.CompareTo(a.Score));
    try { File.WriteAllLines(BoardFile, board.ConvertAll(e => $"{e.Name}|{e.Score}")); }
    catch (IOException) { }
}

void DrawBoard(int x, int y, int count, int size)
{
    DrawText("LEADERBOARD", x, y, size, Color.Gold);
    for (int i = 0; i < Math.Min(count, board.Count); i++)
        DrawText($"{i + 1}. {board[i].Name}  {board[i].Score}", x, y + (i + 1) * (size + 6), size, Color.White);
}

void StartLevel()
{
    zombies.Clear(); shots.Clear(); fx.Clear();
    pos = new Vector3(0, 0, 12); yaw = pitch = jump = jumpSpeed = 0;
time = level == 5 ? 150 : 30; spawn = .3f; ammo = gun.Ammo; reload = cool = hurt = 0;
equip = .5f; spin = buff = marker = 0; stains.Clear();
    dodgeTime = dodgeCool = 0; Array.Clear(potionWait); Array.Fill(tap, -1);

// pistol definition: change damage 22 to 34.  BossMax: change 4000 to 7000.
    boss = new Vector3(0, 0, -12); bossHp = BossMax; phase = 0; phaseTime = 4; wave = -1;
    Change(Screen.Playing);
}
void NewRun() { level = 1; kills = score = 0; hp = 100; skipped = false; gun = pistol; StartLevel(); }
void Damage(float d) { hp = MathF.Max(0, hp - d); hurt = .35f; }

DisableCursor();
SetExitKey(KeyboardKey.Null);   // Esc must not close the booth game
while (!WindowShouldClose())
{
    float dt = MathF.Min(GetFrameTime(), .05f);
    clock += dt; t += dt; hurt -= dt;
    bool click = IsMouseButtonPressed(MouseButton.Left);
    if (state == Screen.Playing) Play(dt);
    else if (state == Screen.Choose)
    {
        int pick = IsKeyPressed(KeyboardKey.One) ? 0 : IsKeyPressed(KeyboardKey.Two) ? 1 : -1;
        if (pick < 0 && t > 5) pick = rng.Next(2);
        if (pick >= 0) { gun = choices[level - 1][pick]; level++; hp = MathF.Min(100, hp + 40); StartLevel(); }
    }
    else if (state == Screen.Name)
    {
        for (int c = GetCharPressed(); c > 0; c = GetCharPressed())
            if (player.Length < 12 && (char.IsLetterOrDigit((char)c) || c == ' ')) { player += (char)c; t = 0; }
        if (IsKeyPressed(KeyboardKey.Backspace) && player.Length > 0) player = player[..^1];
        if (IsKeyPressed(KeyboardKey.Enter) && player.Trim().Length > 0) { player = player.Trim(); NewRun(); }
        else if (t > 30) Change(Screen.Start);
    }
    else if (click && (state == Screen.Start || t > 1)) { player = ""; Change(Screen.Name); }
    else if (state != Screen.Start && t > 10) Change(Screen.Start);
    Draw();
}
CloseWindow();

void Play(float dt)
{
    var mouse = GetMouseDelta();
    yaw += mouse.X * .0025f;
    pitch = Math.Clamp(pitch - mouse.Y * .0025f, -1.2f, 1.2f);

    var fwd = Flat(Forward());
    var right = new Vector3(-fwd.Z, 0, fwd.X);
    var move = Vector3.Zero;
    if (IsKeyDown(KeyboardKey.W)) move += fwd;
    if (IsKeyDown(KeyboardKey.S)) move -= fwd;
    if (IsKeyDown(KeyboardKey.D)) move += right;
    if (IsKeyDown(KeyboardKey.A)) move -= right;
    if (move != Vector3.Zero) pos += Vector3.Normalize(move) * (IsKeyDown(KeyboardKey.LeftShift) || IsKeyDown(KeyboardKey.RightShift) ? 11 : 6) * dt;
    // double-tap a direction to dash
    KeyboardKey[] keys = { KeyboardKey.W, KeyboardKey.S, KeyboardKey.D, KeyboardKey.A };
    Vector3[] dirs = { fwd, -fwd, right, -right };
    dodgeCool -= dt;
    for (int i = 0; i < 4; i++)
    {
        if (!IsKeyPressed(keys[i])) continue;
        if (clock - tap[i] < .3f && dodgeCool <= 0) { dodgeDir = dirs[i]; dodgeTime = .16f; dodgeCool = .8f; }
        tap[i] = clock;
    }
    if (dodgeTime > 0) { dodgeTime -= dt; pos += dodgeDir * 28 * dt; }
    if (level == 5)
        for (int i = 0; i < 4; i++)
        {
            potionWait[i] -= dt;
            if (potionWait[i] <= 0 && hp < 100 && Vector2.Distance(new(pos.X, pos.Z), new(potions[i].X, potions[i].Z)) < 1.4f)
            { hp = MathF.Min(100, hp + 30); potionWait[i] = 12; }
        }
    pos.X = Math.Clamp(pos.X, -14, 14); pos.Z = Math.Clamp(pos.Z, -18, 18);
    if (IsKeyPressed(KeyboardKey.Space) && jump <= 0) jumpSpeed = 7;
    jumpSpeed -= 18 * dt;
    jump = MathF.Max(0, jump + jumpSpeed * dt);
aim = Math.Clamp(aim + (IsMouseButtonDown(MouseButton.Right) ? dt : -dt) * 7, 0, 1);
equip = MathF.Max(0, equip - dt); marker -= dt;
if (move != Vector3.Zero && jump <= 0) bob += dt * 11;
spin = Math.Clamp(spin + (IsMouseButtonDown(MouseButton.Left) ? dt : -dt) * 2, 0, 1);

    time -= dt; cool -= dt; kick = MathF.Max(0, kick - dt * 5);
    if (reload > 0) { reload -= dt; if (reload <= 0) ammo = gun.Ammo; }
    else if (ammo == 0 || (IsKeyPressed(KeyboardKey.R) && ammo < gun.Ammo)) reload = .45f;
else
{
    bool auto = gun.Name is "SMG" or "Rifle" or "Minigun" or "Plasma Cannon";
    bool trigger = auto ? IsMouseButtonDown(MouseButton.Left) : IsMouseButtonPressed(MouseButton.Left);
    if (cool <= 0 && equip <= 0 && trigger && (gun.Name != "Minigun" || spin >= 1)) Fire();
}

    UpdateShots(dt);
    for (int i = fx.Count - 1; i >= 0; i--)
    {
        fx[i] = fx[i] with { Life = fx[i].Life - dt };
        if (fx[i].Life <= 0) fx.RemoveAt(i);
    }

    if (level < 5)
    {
        spawn -= dt;
        if (spawn <= 0) Spawn();
        foreach (var z in zombies)
{
    z.Bite -= dt; z.Flinch -= dt;
    if (z.Hp < z.Last) { z.Flinch = .15f; z.Last = z.Hp; }
    var to = pos - z.Pos; to.Y = 0;
    float rush = (to.Length() < 6 ? 1.35f : 1) * (z.Flinch > 0 ? .4f : 1);
    if (to.Length() > 1.3f) z.Pos += Flat(to) * z.Speed * rush * dt;
    else if (z.Bite <= 0 && jump < 1) { Damage(z.Kind == 2 ? 24 : 10); z.Bite = 1; pitch += .06f; }
}
    }
    else UpdateBoss(dt);

    kills += zombies.RemoveAll(z =>
    {
        if (z.Hp > 0) return false;
        score += z.Head ? 150 : 100;
stains.Add(z.Pos);
        return true;
    });

    bool skip = TestMode && IsKeyPressed(KeyboardKey.N);
    if (skip) skipped = true;
    if (hp <= 0) Change(Screen.Lost);
    else if (level == 5 && (bossHp <= 0 || skip)) { score += 5000 + (int)MathF.Max(0, time) * 100; Change(Screen.Won); }
    else if (level == 5 && time <= 0) Change(Screen.Lost);
    else if (level < 5 && (time <= 0 || skip)) Change(Screen.Choose);
    if (state is Screen.Won or Screen.Lost && !skipped) SaveScore();
}

void Spawn()
{
    int roll = rng.Next(100);
    int kind = level >= 3 && roll < 10 + level * 5 ? 2 : level >= 2 && roll > 65 ? 1 : 0;
    float health = kind == 2 ? 500 : kind == 1 ? 120 : 160;
    var p = new Vector3(rng.Next(-13, 14), 0, -18);
    if (level > 2 && rng.Next(3) == 0) p = new Vector3(rng.Next(2) * 28 - 14, 0, rng.Next(-18, 8));
    zombies.Add(new Zombie { Pos = p, Kind = kind, Hp = health, Max = health, Last = health,
        Speed = (kind == 1 ? 6.6f : kind == 2 ? 2f : 2.6f) + rng.NextSingle() * .6f });
    spawn = 2.3f - level * .3f;
}

void Fire()
{
    cool = gun.Delay; ammo--; kick = 1;
    var f = Forward();
    var right = Flat(new Vector3(-f.Z, 0, f.X));
    var muzzle = Eye() + f * .9f + right * .25f * (1 - aim) - Vector3.UnitY * .2f;
    float spread = gun.Spread * (1 - aim * .6f);
    if (gun.Speed == 0)   // ejected shell casing
        fx.Add((muzzle - f * .3f, muzzle - f * .3f + right * .35f - Vector3.UnitY * .15f, .12f, Color.Orange));
    for (int i = 0; i < gun.Pellets; i++)
    {
        var jitter = new Vector3(rng.NextSingle() - .5f, rng.NextSingle() - .5f, rng.NextSingle() - .5f);
        var dir = Vector3.Normalize(f + jitter * spread * 2);
        if (gun.Speed > 0) { shots.Add(new Shot { Pos = muzzle, Vel = dir * gun.Speed, Gun = gun }); continue; }
        var ray = new Ray(Eye(), dir);
        float best = 60; Zombie? hit = null; bool head = false;
        foreach (var z in zombies)
        {
            var a = GetRayCollisionSphere(ray, z.Pos + new Vector3(0, 2.05f, 0), .3f);
            var b = GetRayCollisionBox(ray, new BoundingBox(z.Pos + new Vector3(-.45f, 0, -.45f), z.Pos + new Vector3(.45f, 1.75f, .45f)));
            if (a.Hit && a.Distance < best) { best = a.Distance; hit = z; head = true; }
            if (b.Hit && b.Distance < best) { best = b.Distance; hit = z; head = false; }
        }
        float damage = gun.Damage;
        if (level == 5)
        {
            var b = BossHit(ray);
            if (b.Distance < best) { best = b.Distance; hit = null; bossHp -= damage * b.Mult; marker = .12f; Blood(ray.Position + dir * best); }
        }
        if (hit != null)
        {
            if (gun.Name == "Shotgun" && best > 9) damage *= .4f;
            hit.Hp -= damage * (head ? 1.8f : 1); hit.Head = head; marker = .12f;
            Blood(ray.Position + dir * best);
        }
        fx.Add((muzzle, Eye() + dir * best, .05f, gun.Name == "Rifle" ? Color.White : Color.Gold));
    }
    float recoil = gun.Kick * (1 - aim * .4f);
    pitch += recoil * .6f;
    yaw += (rng.NextSingle() - .5f) * recoil * .5f;
}

(float Distance, float Mult) BossHit(Ray ray)
{
    var head = GetRayCollisionSphere(ray, boss + new Vector3(0, 5.7f, 0), .8f);
    if (head.Hit) return (head.Distance, 1.5f);
    var body = GetRayCollisionBox(ray, new BoundingBox(boss + new Vector3(-1.2f, 0, -1.2f), boss + new Vector3(1.2f, 5, 1.2f)));
    return body.Hit ? (body.Distance, 1) : (float.MaxValue, 0);
}

void Blood(Vector3 p)
{
    for (int i = 0; i < 5; i++)
        fx.Add((p, p + new Vector3(rng.NextSingle() - .5f, rng.NextSingle() - .6f, rng.NextSingle() - .5f), .2f, Color.Maroon));
}

void UpdateShots(float dt)
{
    for (int i = shots.Count - 1; i >= 0; i--)
    {
        var s = shots[i];
        var old = s.Pos;
        if (s.Gun != null && s.Gun.Name == "Grenade Launcher") s.Vel.Y -= 12 * dt;
        s.Pos += s.Vel * dt; s.Life -= dt;
        bool done = s.Life <= 0 || s.Pos.Y < 0 || MathF.Abs(s.Pos.X) > 15 || MathF.Abs(s.Pos.Z) > 19;
        if (s.Gun == null)   // the King's cast
        {
            if (Vector3.Distance(s.Pos, Eye() - Vector3.UnitY * .4f) < .9f) { Damage(14); done = true; }
        }
        else
        {
            var path = s.Pos - old;
            var ray = new Ray(old, Vector3.Normalize(path));
            float reach = path.Length() + (s.Gun.Name == "Light Blade" ? .9f : .2f);
            foreach (var z in zombies)
            {
                if (s.Hit.Contains(z) || Vector3.Distance(z.Pos + new Vector3(0, 1.2f, 0), s.Pos) > reach + .4f) continue;
                s.Hit.Add(z);
                if (s.Gun.Splash > 0) { done = true; break; }
                z.Hp -= s.Gun.Damage; Blood(s.Pos);
            }
            var b = BossHit(ray);
            bool onBoss = level == 5 && b.Distance < reach && !s.HitBoss;
            if (onBoss) { s.HitBoss = true; bossHp -= s.Gun.Damage * b.Mult; Blood(s.Pos); if (s.Gun.Splash > 0) done = true; }
            if (done && s.Gun.Splash > 0)
            {
                foreach (var z in zombies)
                    if (Vector3.Distance(z.Pos + Vector3.UnitY, s.Pos) < s.Gun.Splash) z.Hp -= s.Gun.Damage;
                for (int k = 0; k < 24; k++)
                    fx.Add((s.Pos, s.Pos + Vector3.Normalize(new Vector3(rng.Next(-9, 10), rng.Next(1, 10), rng.Next(-9, 10))) * s.Gun.Splash * .6f, .2f, Color.Orange));
            }
        }
        if (done) shots.RemoveAt(i);
    }
}

void UpdateBoss(float dt)
{
    bool rage = bossHp < BossMax / 2;
    buff -= dt;
    float rate = (rage ? 1.35f : 1) * (buff > 0 ? 1.3f : 1);
    phaseTime -= dt * rate; cast -= dt * rate;
    var to = Flat(pos - boss);
    var side = new Vector3(-to.Z, 0, to.X);
    if (phase == 0)
    {
        boss += (to * (Vector3.Distance(pos, boss) > 9 ? 4 : 0) + side * MathF.Sin(clock * 1.5f) * 5) * dt * rate;
        if (cast <= 0)
        {
            var from = boss + new Vector3(0, 4.8f, 0);
            var aimDir = Vector3.Normalize(Eye() - Vector3.UnitY * .4f - from);
            for (int i = rage ? -1 : 0; i <= (rage ? 1 : 0); i++)
                shots.Add(new Shot { Pos = from, Vel = Vector3.Normalize(aimDir + side * i * .22f) * (rage ? 19 : 15) });
            cast = .55f;
        }
    }
    if (phase == 1 && phaseTime < 1 && wave < 0 && !struck) { wave = 0; struck = true; waveCenter = boss; }
    if (phase == 2) bossHp = MathF.Min(BossMax, bossHp + 180 * dt);   // potion heals
    if (phase == 3)
    {
        boss += dash * 24 * rate * dt;
        if (!struck && Vector3.Distance(pos, boss) < 2.2f) { Damage(35); struck = true; }
    }
    boss.X = Math.Clamp(boss.X, -13, 13); boss.Z = Math.Clamp(boss.Z, -17, 17);
    if (wave >= 0)
    {
        float before = wave;
        wave += 14 * dt;
        var flat = pos - waveCenter; flat.Y = 0;
        if (flat.Length() > before && flat.Length() <= wave && jump < .5f) Damage(25);
        if (wave > 40) wave = -1;
    }
    if (phaseTime <= 0)
    {
        if (phase == 2) buff = 5;   // faster after drinking
        phase = (phase + 1) % 4; struck = false;
        phaseTime = phase == 0 ? 4 : phase == 1 ? 2 : phase == 2 ? 1.3f : 1;
        if (phase == 3) dash = to;
    }
}

void Limb(Vector3 a, Vector3 b, float r, Color c) => DrawCylinderEx(a, b, r, r * .8f, 8, c);

// Draws a figure turned to face the player.
void Figure(Vector3 at, float s, Color skin, Color cloth, float step, bool king)
{
    var f = Flat(pos - at);
    var r = new Vector3(f.Z, 0, -f.X);
    Vector3 P(float x, float y, float z) => at + (r * x + f * z) * s + new Vector3(0, y * s, 0);
    Limb(P(-.2f, .95f, 0), P(-.22f, 0, step), .15f * s, cloth);
    Limb(P(.2f, .95f, 0), P(.22f, 0, -step), .15f * s, cloth);
    Limb(P(0, .9f, 0), P(0, 1.7f, .1f), .33f * s, cloth);
    DrawSphere(P(0, 2.02f, .15f), .26f * s, skin);
    DrawSphere(P(-.09f, 2.06f, .38f), .045f * s, Color.Red);
    DrawSphere(P(.09f, 2.06f, .38f), .045f * s, Color.Red);
    Limb(P(-.1f, 1.9f, .38f), P(.1f, 1.9f, .38f), .035f * s, Color.Black);
    if (!king)
    {
        Limb(P(-.38f, 1.6f, 0), P(-.3f, 1.4f + step * .3f, .8f), .1f * s, skin);
        Limb(P(.38f, 1.6f, 0), P(.3f, 1.3f - step * .3f, .8f), .1f * s, skin);
        DrawSphere(P(.1f, 1.35f, .36f), .1f * s, Color.Maroon);
        DrawSphere(P(0, 1.88f, .32f), .09f * s, Color.Maroon);                 // torn jaw
for (int i = 0; i < 3; i++)                                             // exposed ribs
    Limb(P(-.2f, 1.45f - i * .14f, .36f), P(.05f, 1.4f - i * .14f, .4f), .025f * s, Color.Beige);
for (int i = -1; i <= 1; i++)                                           // claws
{
    Limb(P(-.3f, 1.4f + step * .3f, .8f), P(-.3f + i * .08f, 1.3f + step * .3f, 1f), .025f * s, Color.Black);
    Limb(P(.3f, 1.3f - step * .3f, .8f), P(.3f + i * .08f, 1.2f - step * .3f, 1f), .025f * s, Color.Black);
}
        return;
    }
    float raise = phase == 1 && phaseTime > 1 ? 1.1f : 0;
    Limb(P(-.38f, 1.65f, 0), P(-.75f, 1.2f + raise, .3f), .12f * s, cloth);
    Limb(P(.38f, 1.65f, 0), P(.75f, 1.2f, .3f), .12f * s, cloth);
    var tip = phase == 3 ? P(.75f, 1.3f, 1.9f) : P(.75f, 2.7f, .3f);
    var end = phase == 3 ? P(.75f, 1.2f, -.7f) : P(.75f, .1f, .3f);
    Limb(end, tip, .04f * s, Color.Gray);
    DrawCylinderEx(tip, tip + Vector3.Normalize(tip - end) * .9f, .14f * s, 0, 6, Color.LightGray);
    var top = P(-.75f, 2 + raise, .35f);
    Limb(P(-.75f, .8f + raise, .3f), top, .06f * s, Color.DarkBrown);
    Limb(top - r * .7f, top + r * .7f, .25f * s, Color.DarkGray);
    DrawSphere(top, .15f * s, Color.SkyBlue);
    Limb(P(0, 1.7f, -.25f), P(0, .1f, -.7f), .45f * s, new Color(60, 0, 10, 255));
    DrawCylinderEx(P(0, 2.2f, .15f), P(0, 2.35f, .15f), .28f * s, .3f * s, 8, Color.Black);
    for (int i = 0; i < 6; i++)
    {
        var p = P(MathF.Cos(i) * .25f, 2.33f, .15f + MathF.Sin(i) * .25f);
        DrawCylinderEx(p, p + new Vector3(0, .3f * s, 0), .06f * s, 0, 5, Color.Black);
    }
    DrawSphere(P(0, 2.29f, .45f), .08f * s, Color.Red);
    var aura = phase == 2 ? Color.Lime : Color.Purple;
    for (int i = 0; i < 40; i++)
        DrawSphere(P(MathF.Cos(i + clock * 2) * .9f, (i * .13f + clock) % 2.8f, MathF.Sin(i + clock * 2) * .9f), .05f * s, aura);
    if (phase == 2) DrawSphere(P(0, 1.85f, .55f), .13f * s, Color.Lime);
foreach (int d in new[] { -1, 1 })
{
    DrawCylinderEx(P(d * .2f, 2.2f, .1f), P(d * .6f, 2.65f, 0), .09f * s, 0, 6, Color.Beige);
    DrawCylinderEx(P(d * .45f, 1.7f, 0), P(d * .8f, 2.1f, -.1f), .18f * s, 0, 6, Color.Black);
}
DrawSphere(P(0, 2.5f, .42f), .06f * s + .02f * MathF.Sin(clock * 8), Color.Red);
if (phase == 1)
{
    var a = top + new Vector3(0, 9, 0);
    for (int i = 1; i <= 8; i++)
    {
        var b = Vector3.Lerp(top + new Vector3(0, 9, 0), top, i / 8f);
        if (i < 8) b += r * MathF.Sin(i * 7 + clock * 40) * .6f;
        DrawCylinderEx(a, b, .08f, .08f, 5, Color.SkyBlue); a = b;
    }
}
}

void DrawRoom()
{
    bool castle = level == 5;
    var floor = castle ? new Color(30, 10, 14, 255) : new Color(42, 38, 36, 255);
    var wall = castle ? new Color(24, 16, 30, 255) : new Color(56, 50, 46, 255);
    float tall = castle ? 14 : 7;
    DrawPlane(Vector3.Zero, new Vector2(30, 38), floor);
    foreach (int s in new[] { -1, 1 })
    {
        DrawCube(new Vector3(s * 15.2f, tall / 2, 0), .4f, tall, 38, wall);
        DrawCube(new Vector3(0, tall / 2, s * 19.2f), 30, tall, .4f, wall);
        for (int z = -15; z <= 15; z += 6)
        {
            DrawCube(new Vector3(s * 14.8f, tall / 2, z), .6f, tall, .8f, Color.Black);
            float flame = .2f + .05f * MathF.Sin(clock * 12 + z);
            DrawSphere(new Vector3(s * 14.4f, 3, z), flame, Color.Orange);
            DrawCube(new Vector3(s * 14.95f, 1.5f + (z & 3) * .4f, z + 3), .05f, 1.6f, .5f, Color.Maroon);
            if (castle) DrawCube(new Vector3(s * 14.9f, 8, z + 3), .1f, 6, 2, new Color(100, 0, 10, 255));
        }
    }
    for (int i = 0; i < 22; i++)
        DrawCylinder(new Vector3(i * 17 % 27 - 13, .01f + i * .0005f, i * 23 % 35 - 17), .3f + i % 4 * .3f, .3f + i % 4 * .3f, .01f, 9, new Color(90, 0, 0, 255));
for (int z = -16; z <= 16; z += 8) DrawCube(new Vector3(0, tall - .3f, z), 30, .5f, .7f, Color.Black);
foreach (var p in stains) DrawCylinder(p + new Vector3(0, .05f, 0), .9f, .9f, .01f, 12, new Color(110, 0, 0, 255));
for (int i = 0; i < 26; i++)
    DrawSphere(new Vector3(i % 2 == 0 ? -15 : 15, .5f + i * 7 % 30 * .1f, i * 13 % 36 - 18), .15f + i % 3 * .12f, new Color(80, 0, 0, 255));
    if (castle)
        for (int i = 0; i < 4; i++)
        {
            if (potionWait[i] > 0) continue;
            var p = potions[i] + new Vector3(0, .5f + .1f * MathF.Sin(clock * 3), 0);
            DrawSphere(p, .3f, Color.Lime);
            DrawCylinder(p + new Vector3(0, .2f, 0), .09f, .09f, .3f, 8, Color.White);
            DrawCircle3D(potions[i] + new Vector3(0, .08f, 0), 1, Vector3.UnitX, 90, Color.Lime);
        }
    if (!castle) return;
    DrawCube(new Vector3(0, 1, -18), 8, 2, 2, Color.Black);       // throne
    DrawCube(new Vector3(0, 4, -18.8f), 4, 8, .5f, Color.Black);
    foreach (int s in new[] { -3, 3 })
    {
        DrawCylinderEx(new Vector3(s, 2, -18), new Vector3(s, 9, -18), .6f, 0, 6, Color.Black);
        DrawSphere(new Vector3(s, 2.5f, -17), .5f, Color.Red);
    }
    DrawSphere(new Vector3(0, 10, -18.5f), 1.2f, Color.Maroon);
DrawCube(new Vector3(0, .02f, 0), 5, .02f, 36, new Color(75, 0, 8, 255));          // red carpet
DrawSphere(new Vector3(-9, 10, -18.9f), 2.2f, new Color(170, 20, 20, 255));        // blood moon
for (int x = -12; x <= 12; x += 6)
{
    DrawCylinderEx(new Vector3(x, 14, -6), new Vector3(x, 8, -6), .06f, .06f, 5, Color.DarkGray);   // chains
    DrawSphere(new Vector3(x, 7.7f, -6), .4f, Color.Beige);                                         // hanging skulls
    DrawSphere(new Vector3(x - .13f, 7.75f, -5.65f), .09f, Color.Red);
    DrawSphere(new Vector3(x + .13f, 7.75f, -5.65f), .09f, Color.Red);
}
}

void DrawGun()
{
    var view = new Camera3D(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY, 60, CameraProjection.Perspective);
    BeginMode3D(view);
    Rlgl.DrawRenderBatchActive();
    Rlgl.DisableDepthTest();
    float k = kick * .12f, drop = reload > 0 ? .25f : 0;
drop += equip;
Vector3 G(float x, float y, float z) => new(.32f * (1 - aim) + x + MathF.Cos(bob * .5f) * .015f, -.3f + y - drop + aim * .08f + MathF.Abs(MathF.Sin(bob * .5f)) * .02f, -1.1f + z + k);
var skin = new Color(190, 140, 110, 255);
DrawCylinderEx(G(.2f, -.35f, .6f), G(.02f, -.12f, .15f), .09f, .055f, 8, skin);          // right arm
if (gun.Name is not ("Pistol" or "Light Blade"))
    DrawCylinderEx(G(-.4f, -.35f, .3f), G(-.04f, -.08f, -.3f), .08f, .045f, 8, skin);     // left arm
    void Tube(float x, float y, float from, float to, float r, Color c) => DrawCylinderEx(G(x, y, from), G(x, y, to), r, r, 10, c);
    void Box(float y, float z, float w, float h, float d, Color c) { DrawCube(G(0, y, z), w, h, d, c); DrawCubeWires(G(0, y, z), w, h, d, Color.Black); }
    var metal = new Color(70, 72, 80, 255);
    switch (gun.Name)
    {
        case "Pistol": Box(-.1f, .15f, .08f, .2f, .1f, Color.DarkBrown); Box(.03f, 0, .09f, .09f, .4f, metal); break;
        case "Shotgun": Tube(-.04f, .02f, -.7f, .1f, .04f, metal); Tube(.04f, .02f, -.7f, .1f, .04f, metal); Box(-.04f, .2f, .16f, .14f, .4f, Color.Brown); break;
        case "SMG": Tube(0, .02f, -.45f, -.1f, .03f, metal); Box(-.18f, .05f, .07f, .25f, .1f, Color.Black); Box(0, .15f, .12f, .14f, .45f, metal); break;
        case "Rifle": Tube(0, .02f, -.75f, -.1f, .025f, Color.Black); Box(-.17f, 0, .07f, .22f, .12f, Color.Black); Box(0, .1f, .11f, .13f, .65f, Color.DarkGreen); Box(.11f, .05f, .05f, .06f, .2f, Color.Black); break;
        case "Crossbow": Tube(0, .02f, -.6f, .3f, .04f, Color.Brown); DrawCylinderEx(G(-.35f, .02f, -.3f), G(0, .02f, -.55f), .025f, .025f, 8, metal); DrawCylinderEx(G(.35f, .02f, -.3f), G(0, .02f, -.55f), .025f, .025f, 8, metal); Tube(0, .08f, -.65f, 0, .012f, Color.LightGray); break;
        case "Minigun":
            for (int i = 0; i < 6; i++) { float a = i + (kick > 0 ? clock * 25 : 0); Tube(MathF.Cos(a) * .09f, MathF.Sin(a) * .09f, -.8f, 0, .025f, metal); }
            Box(0, .2f, .28f, .28f, .35f, Color.DarkGray); break;
        case "Grenade Launcher": Tube(0, .02f, -.55f, .1f, .11f, Color.DarkGreen); Box(-.06f, .2f, .2f, .2f, .3f, Color.Brown); break;
        case "Plasma Cannon":
            Box(-.04f, .15f, .2f, .18f, .5f, Color.DarkBlue);
            for (int i = 0; i < 3; i++) Tube(0, .02f, -.2f - i * .17f, -.12f - i * .17f, .12f - i * .02f, Color.SkyBlue);
            DrawSphere(G(0, .02f, -.65f), .07f, Color.White); break;
        default:
            Tube(0, -.05f, -.05f, .25f, .04f, Color.DarkGray);
            DrawCylinderEx(G(0, -.05f, -.05f), G(-.25f - kick * .5f, .45f - kick * .4f, -.6f), .035f, .01f, 8, Color.SkyBlue); break;
    }
if (kick > .7f && gun.Speed == 0)
{
    float size = gun.Name == "Shotgun" ? .16f : gun.Name == "Minigun" ? .12f : .07f;
    var tip = G(0, .02f, gun.Name == "Pistol" ? -.25f : -.85f);
    DrawSphere(tip, size * .6f, Color.White);
    for (int i = 0; i < 6; i++)
        DrawCylinderEx(tip, tip + new Vector3(MathF.Cos(i + clock * 30), MathF.Sin(i + clock * 30), -.5f) * size * 1.6f, size * .4f, 0, 5, Color.Orange);
}
    Rlgl.DrawRenderBatchActive();
    Rlgl.EnableDepthTest();
    EndMode3D();
}

void Text(string s, int y, int size, Color c) => DrawText(s, (W - MeasureText(s, size)) / 2, y, size, c);

void Bar(Vector3 at, float part, int width)
{
    if (Vector3.Dot(at - Eye(), Forward()) <= 0) return;
    var p = GetWorldToScreen(at, Cam());
    DrawRectangle((int)p.X - width / 2, (int)p.Y, width, 7, Color.Black);
    DrawRectangle((int)p.X - width / 2, (int)p.Y, (int)(width * MathF.Max(0, part)), 7, Color.Red);
}

void Draw()
{
    BeginDrawing();
    ClearBackground(new Color(8, 4, 10, 255));
    BeginMode3D(Cam());
    DrawRoom();
    foreach (var z in zombies)
    {
        var skin = z.Kind == 1 ? Color.Gold : new Color(100, 130, 85, 255);
        var cloth = z.Kind == 2 ? Color.DarkGray : z.Kind == 1 ? new Color(130, 100, 20, 255) : new Color(65, 45, 40, 255);
        Figure(z.Pos, 1, skin, cloth, MathF.Sin(clock * z.Speed * 2.5f) * .35f, false);
        if (z.Kind == 2) DrawSphere(z.Pos + new Vector3(0, 2.16f, 0), .27f, Color.DarkGray);
    }
    if (level == 5) Figure(boss, 2.8f, new Color(170, 160, 175, 255), new Color(18, 12, 22, 255), MathF.Sin(clock * 5) * .25f, true);
    foreach (var s in shots) DrawSphere(s.Pos, s.Gun == null ? .4f : s.Gun.Name == "Crossbow" ? .08f : .2f, s.Gun == null ? Color.Magenta : s.Gun.Name == "Grenade Launcher" ? Color.DarkGreen : Color.SkyBlue);
    foreach (var e in fx) DrawLine3D(e.A, e.B, e.C);
    if (level == 5 && wave >= 0)
        for (int i = 0; i < 5; i++) DrawCircle3D(waveCenter + new Vector3(0, .1f + i * .1f, 0), wave, Vector3.UnitX, 90, Color.SkyBlue);
    EndMode3D();

    if (state == Screen.Playing)
    {
foreach (var z in zombies)
{
    var at = z.Pos + new Vector3(0, 2.55f, 0);
    Bar(at, z.Hp / z.Max, 60);
    if (Vector3.Dot(at - Eye(), Forward()) > 0)
    {
        var p = GetWorldToScreen(at, Cam());
        DrawText($"{MathF.Ceiling(MathF.Max(0, z.Hp))}", (int)p.X - 14, (int)p.Y - 18, 16, Color.White);
    }
}
if (marker > 0) Text("x", H / 2 - 18, 36, Color.Red);                                   // hit marker
DrawRectangleGradientV(0, 0, W, 200, new Color(0, 0, 0, 200), new Color(0, 0, 0, 0));   // darkness
DrawRectangleGradientV(0, H - 200, W, 200, new Color(0, 0, 0, 0), new Color(0, 0, 0, 200));
        DrawGun();
        DrawCircleLines(W / 2, H / 2, 6 + gun.Spread * 500 + kick * 8, Color.White);
        DrawRectangle(20, H - 50, 300, 24, Color.Black);
        DrawRectangle(20, H - 50, (int)(hp * 3), 24, Color.Red);
        DrawText($"{gun.Name}  {(reload > 0 ? "RELOADING" : ammo.ToString())}", W - 420, H - 50, 28, Color.White);
        DrawText($"SCORE {score}", 20, 20, 30, Color.White);
        DrawText(level == 5 ? "THE CASTLE" : $"MAP POINT {level}/4", W - 280, 20, 30, Color.White);
        Text($"{MathF.Ceiling(time)}", 20, 46, Color.Gold);
        if (level == 5)
        {
            DrawRectangle(340, 80, 600, 18, Color.DarkGray);
            DrawRectangle(340, 80, (int)(600 * MathF.Max(0, bossHp) / BossMax), 18, Color.Red);
            string warn = phase == 1 ? "HAMMER! JUMP THE WAVE" : phase == 2 ? "HE DRINKS... GET READY" : phase == 3 ? "DODGE THE SPEAR!" : "KING OF THE DARK";
            Text(warn, 108, 28, phase == 0 ? Color.White : Color.Orange);
        }
        DrawBoard(20, 70, 5, 18);
        if (hurt > 0) DrawRectangle(0, 0, W, H, new Color(160, 0, 0, 90));
    }
    else
    {
        DrawRectangle(0, 0, W, H, new Color(0, 0, 0, 170));
        if (state == Screen.Name)
        {
            Text("ENTER YOUR NAME", 220, 50, Color.Red);
            Text(player + "_", 330, 44, Color.White);
            Text("Press ENTER to play", 440, 28, Color.Gold);
        }
        else if (state == Screen.Start)
        {
            DrawBoard(40, 40, 10, 24);
            Text("KING OF THE DARK", 200, 70, Color.Red);
            Text("WASD move (double-tap: dash)   SHIFT run   SPACE jump   MOUSE aim/shoot   R reload", 340, 26, Color.White);
            Text("Click to start", 420, 30, Color.Gold);
        }
        else if (state == Screen.Choose)
        {
            Text($"MAP POINT {level} CLEARED", 180, 50, Color.Green);
            for (int i = 0; i < 2; i++) Text($"Press {i + 1}:  {choices[level - 1][i].Name} - {choices[level - 1][i].Info}", 320 + i * 70, 32, Color.White);
            Text($"{MathF.Ceiling(5 - t)}", 500, 40, Color.Gold);
        }
        else
        {
            Text(state == Screen.Won ? "THE KING HAS FALLEN" : "DARKNESS WINS", 220, 60, Color.Red);
            Text($"Kills {kills}   Score {score}   Weapon {gun.Name}", 340, 34, Color.White);
            Text("Click for next player", 440, 30, Color.Gold);
            DrawBoard(40, 40, 10, 24);
        }
    }
    EndDrawing();
}

enum Screen { Name, Start, Playing, Choose, Won, Lost }
record Gun(string Name, string Info, float Delay, float Damage, float Spread, int Pellets, int Ammo, float Speed, float Splash, float Kick);
class Shot { public Vector3 Pos, Vel; public Gun? Gun; public float Life = 4; public bool HitBoss; public HashSet<Zombie> Hit = new(); }
class Zombie { public Vector3 Pos; public int Kind; public float Speed, Hp, Max, Bite; public bool Head; public float Last, Flinch; }