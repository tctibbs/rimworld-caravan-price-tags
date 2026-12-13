# Publishing

1. Build the DLL, see [Developing](../docs/DEVELOPING.md).
2. Push everything and make the GitHub repo public. The Workshop page loads its images from it, and the mod links to it.
3. Make a copy of the whole repo. In the copy, delete everything except `1.6`, `About`, `Languages` and `LICENSE`.
4. Put the copy in the game's `Mods` folder. If this repo is linked or copied there too, take it out first. Then turn on dev mode and upload the mod from the mod list.
5. The upload creates `About/PublishedFileId.txt` in the copy. Put it in this repo and commit it, or you won't be able to update the mod later.
6. On the mod's Workshop page, paste `description.bbcode` in as the description. Replace `{MEDIA}` with `https://raw.githubusercontent.com/tctibbs/caravan-price-tags/main/docs/media`.
7. Add the images from `gallery/` in order, and set Harmony as a required item.
8. Set the page's visibility to Public.
9. In the README, replace the text under Install with a link to the Workshop page.

Once it's published, the package id `tctibbs.caravanpricetags` can't be changed.
