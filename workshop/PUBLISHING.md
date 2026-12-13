# Publishing

Everything is ready. To publish:

1. Build the DLL: [Developing](../docs/DEVELOPING.md).
2. Make the GitHub repo public: the Workshop page and the mod's link use it.
3. In a copy of this folder, keep only `1.6`, `About`, `Languages`, `LICENSE` and `LoadFolders.xml`.
4. If this repo is linked into the game's `Mods` folder, remove the link. Put the copy there and upload it from the mod list (dev mode on).
5. Copy the new `About/PublishedFileId.txt` back into this repo and commit it: updates need it.
6. Paste `description.bbcode`, with `{MEDIA}` replaced by `https://raw.githubusercontent.com/tctibbs/pack-what-sells/main/docs/media`.
7. Add the images in `gallery/` in order, and Harmony as a required item.
8. Set the page's visibility to Public.
9. Put the Workshop link in the README's Install section.

The package id `tctibbs.packwhatsells` can't change after that.
