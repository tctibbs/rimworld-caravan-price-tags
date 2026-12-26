# Developing

You need the .NET 8 SDK, RimWorld 1.6 and Harmony (from the Workshop, or in `Mods\Harmony`). It won't build against 1.7. In Steam you can go back to 1.6 under RimWorld > Properties > Betas > `version-1.6`.

Then run this in the repo's folder, with the path to your own RimWorld 1.6:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -RimWorldDir "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
```

The DLL it builds works on 1.7 too. To try it in the game, link or copy this repo into the game's `Mods` folder.

You can also build it without the game. This uses reference packages from NuGet:

```
dotnet build Source/CaravanPriceTags.csproj -c Release -p:UseRefPackages=true
```

| File | What's in it |
|---|---|
| `Source/Patches.cs` | The Harmony patches on the caravan window, and all the drawing |
| `Source/TradeView.cs` | Works out what the destination buys and what it pays |
| `Languages/English/Keyed` | All the text shown in the game |
