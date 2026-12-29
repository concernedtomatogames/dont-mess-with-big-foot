# Don't Mess With Big Foot

Cartoonish 3D game. Unity 6.7 LTS (`6000.7.1f1`), URP, new Input System.

## Rules

- Commit author and committer must always be `concernedtomatogames`, never Santiago's personal identity. It is set in
  this repo's local git config; in a fresh clone, set `user.name` and `user.email` locally before the first commit.
- Never attribute Claude in commits or pull requests: no `Co-Authored-By`, no "Generated with" lines.
- Always commit after implementing a feature.
- Commit every asset together with its `.meta` file.
- `TO-DO.md` is the implementation plan. Read its "How to use this file" section before building a feature, and update it
  in the same commit. Mark finished features as done; never delete them.
- Every feature with something to see needs 1 or 2 screenshots from the running game, no more, saved in `Screenshots/`.
  Look at them before calling the feature done.
- Every feature shared between players must pass the two-instance sync test described in `TO-DO.md`.
- Every 3D object in the game must exist as a `.blend` file that can be edited later in Blender, even if a headless
  Python script creates it. Don't build models from Unity primitives or from meshes generated in C#.
- Each 3D object should ideally be a single Blender object with a single mesh. Its parts can be loose, unconnected
  islands (a hand that doesn't touch the arm is fine), but not separate objects for the face, the head or the hands.

## Git

- Remote: `git@github.com-tomato:concernedtomatogames/dont-mess-with-big-foot.git`
- Always authenticate to the remote over SSH with the `github.com-tomato` host alias (defined in `~/.ssh/config`),
  which logs in as `concernedtomatogames`. Never use HTTPS or plain `github.com`: they use a different account.
- To check access: `ssh -T git@github.com-tomato` should greet `concernedtomatogames`.
- If a GitHub URL is given as `https://github.com/concernedtomatogames/...`, rewrite it to the alias form.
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
