# Developing

## Build

You need the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). You don't need the game to build: the RimWorld and Harmony references come from NuGet.

```
dotnet build Source/CaravanPriceTags.csproj -c Release -p:UseRefPackages=true
```

This writes the DLL to `1.6/Assemblies`. The mod is built against RimWorld 1.6 and runs on 1.6 and 1.7.

To build against your own copy of the game instead, you need RimWorld 1.6 and Harmony. On Windows, run this with the path to your RimWorld folder:

```powershell
powershell -ExecutionPolicy Bypass -File tools\build.ps1 -RimWorldDir "<your RimWorld folder>"
```

## Try it in the game

Link or copy this repo into the game's `Mods` folder. You need Harmony. If you're subscribed to the mod on the Workshop, unsubscribe first, so the game doesn't find two copies.

## Pull requests

GitHub builds every pull request. Please say which game version you tested on.

## Files

| File | What's in it |
|---|---|
| `Source/Patches.cs` | The Harmony patches on the caravan window, and all the drawing |
| `Source/TradeView.cs` | Works out what the destination buys and what it pays |
| `Languages/English/Keyed` | All the text shown in the game |
