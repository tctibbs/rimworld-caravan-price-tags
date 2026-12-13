# Developing

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -RimWorldDir <RimWorld 1.6 folder>
```

Needs the .NET 8 SDK and a 1.6 install with Harmony in `Mods\Harmony`. The same DLL runs on 1.7. To play it, link or copy this repo into the game's `Mods` folder.

| File | Holds |
|---|---|
| `Source/Patches.cs` | Harmony patches on the caravan window; all the drawing |
| `Source/TradeView.cs` | What the destination buys and pays |
| `Languages/English/Keyed` | Texts |
