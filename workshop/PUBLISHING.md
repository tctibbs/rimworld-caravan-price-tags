# Publishing

1. Build the DLL, see [Developing](../docs/DEVELOPING.md).
2. Push everything and make the GitHub repo public. The Workshop page loads its images from it, and the mod links to it.
3. Delete `Source/obj` if it's there. Everything in the folder gets uploaded.
4. With the repo linked or copied into the game's `Mods` folder, turn on dev mode. In the mod list, pick the mod and choose Advanced... > Upload to Steam Workshop.
5. The upload creates `About/PublishedFileId.txt`. Commit it, or you won't be able to update the mod later.
6. On the mod's Workshop page, paste `description.bbcode` in as the description. Replace `{MEDIA}` with `https://raw.githubusercontent.com/tctibbs/rimworld-caravan-price-tags/main/docs/media`.
7. Add the images from `gallery/` in order, and set Harmony as a required item.
8. Set the page's visibility to Public.
9. Add a link to the Workshop page at the top of the README.

Once it's published, the package id `tctibbs.caravanpricetags` can't be changed.
