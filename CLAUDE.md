# Don't Mess With Big Foot

Cartoonish 3D game. Unity 6.7 LTS (`6000.7.1f1`), URP, new Input System.

## Rules

- Never attribute Claude in commits or pull requests: no `Co-Authored-By`, no "Generated with" lines.
- Always commit after implementing a feature.
- Commit every asset together with its `.meta` file.

## Git

- Remote: `git@github.com-tomato:concernedtomatogames/dont-mess-with-big-foot.git`. Keep the
  `github.com-tomato` SSH alias; plain `github.com` logs in with a different account.
- Binary assets go through Git LFS (see `.gitattributes`).

## Performance target

**About 30 fps on Ultra at 1920x1080 on an Intel Iris Xe integrated GPU** (i7-1195G7, 16 GB RAM).
Every feature has to fit in that 33 ms frame.

- Quality levels: Low, Medium, High, Ultra (default). Each has its own `Assets/Settings/URP_<Level>.asset`.
- High and Ultra use `Renderer_High` (Forward+ with half-resolution SSAO); Low and Medium use `Renderer_Low` (no SSAO).
- The opaque texture is off in every level. Turning it on costs an extra full-screen copy.
- iGPUs are limited by memory bandwidth: avoid overdraw, large transparent effects and extra full-screen passes.
- Measure in a build, not in the editor.

Baseline before any game content (build, 1080p, stress scene with 2,500 primitives, 6 extra lights, 2 of them with shadows):
Ultra 27 ms, High 22 ms, Medium 12 ms, Low 10 ms.
