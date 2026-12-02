# Bundled wallpapers

Put 5–6 **legally redistributable** looping videos here (MP4/WebM, ideally 1080p–4K H.264/VP9, 10–30 s, loopable).
They are copied next to AETHER.exe, registered as "Default Wallpapers" on first launch and work offline.

Only use CC0 / public-domain / explicitly redistributable sources (e.g. Pexels or Pixabay content licences allow
free use, but check the current licence text and that redistribution *as part of an app bundle* is permitted;
Mixkit and NASA media have their own terms). Record each file's source + licence in `assets/wallpapers.manifest.json`
and run `scripts/fetch-default-wallpapers.ps1`.

No placeholder or fake entries are created: with this folder empty the Default Wallpapers page shows an empty state.
