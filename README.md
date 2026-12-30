# King of the Dark

A first-person arcade shooter built for Cloud9 and JetBrains event booths.
Survive four zombie stages, pick a new weapon after each one, then face the King alone in his castle.

**Category 3: Event Mini Game** (Cloud9 x JetBrains Sky's the Limit Hackathon)

## Play (Windows)

1. Download the zip from the [Releases](../../releases) page.
2. Extract it and run the `.exe`. No .NET install and no Wi-Fi needed.
3. Click, type your name, press Enter.

Windows may show an "unknown publisher" warning. Quit with Alt+F4.

## Controls

| Action | Input |
| --- | --- |
| Move | W A S D |
| Sprint | Shift |
| Dash | Double-tap W, A, S or D |
| Jump | Space |
| Look | Mouse |
| Shoot | Left click |
| Aim | Right click (hold) |
| Reload | R |

## How it works

- **Stages 1 to 4:** survive 30 seconds each, then choose one of two weapons (press 1 or 2).
- **Zombies:** walkers, fast yellow runners and tough armored ones.
- **Final boss:** 150 seconds to defeat the King. He casts projectiles, sends a hammer shockwave (jump over it), drinks a healing potion and charges with his spear (dash away).
- **Healing:** walk over the green potions in the castle.
- **Score:** 100 per kill, 150 for a headshot finish, plus a boss bonus of 5000 and 100 per second left.

## Weapons

Pistol, Shotgun, SMG, Rifle, Crossbow, Minigun, Grenade Launcher, Plasma Cannon and Light Blade.

## Booth features

- Local leaderboard saved in `leaderboard.txt`. Each name keeps its best score.
- Works fully offline.
- Resets between players. End and name-entry screens return to the start if left idle.
- Delete `leaderboard.txt` to reset the scores.

## Run from source

Requires the .NET SDK. Open the project in JetBrains Rider and press Run, or:

```
dotnet run
```

## Built with

- C# and [Raylib-cs](https://github.com/raylib-cs/raylib-cs)
- JetBrains Rider: _[describe what you used it for, such as running, debugging or refactoring]_
- AI assistance: Claude helped write and revise gameplay code. _[add any other tools]_

All visuals are drawn in code with original names and designs.

## License

MIT. See [LICENSE](LICENSE).
