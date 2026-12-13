# Publishing

1. Build the DLL, see [Developing](../docs/DEVELOPING.md).
2. Push everything and make the GitHub repo public. The Workshop page loads its images from it, and the mod links to it.
3. If the repo is linked or copied into the game's `Mods` folder, remove that first: the game only loads one copy of a mod. Then make a folder in `Mods` and copy only `About`, `1.6`, `Languages` and `LICENSE` into it. The game uploads everything in the folder, so don't upload the repo itself: its `.git` would go with it.
4. Turn on dev mode. In the mod list, pick the mod and choose Advanced... > Upload to Steam Workshop.
5. The upload creates `About/PublishedFileId.txt`. Copy it back to the repo and commit it, or you won't be able to update the mod later.
6. On the mod's Workshop page, paste `description.bbcode` in as the description. Replace `{MEDIA}` with `https://raw.githubusercontent.com/tctibbs/rimworld-caravan-price-tags/main/docs/media`.
7. Add the images from `gallery/` in order, and set Harmony as a required item.
8. Set the page's visibility to Public.
9. Add a link to the Workshop page at the top of the README.
10. Make a GitHub release with the same version and change note, and attach a zip of the folder you uploaded.

Once it's published, the package id `tctibbs.caravanpricetags` can't be changed.
