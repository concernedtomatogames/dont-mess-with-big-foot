# Don't Mess With Big Foot

Cartoonish 3D game. Unity 6.7 LTS (`6000.7.1f1`), URP, new Input System.

## Rules

- Commit author and committer must always be `concernedtomatogames`, never Santiago's personal identity. It is set in
  this repo's local git config; in a fresh clone, set `user.name` and `user.email` locally before the first commit.
- Never attribute Claude in commits or pull requests: no `Co-Authored-By`, no "Generated with" lines.
- Always commit after implementing a feature, and by default bring it to `main` right away, without asking. Push `main` to the
  remote every 10 features. See "Sharing `main`" below.
- Commit every asset together with its `.meta` file.
- `TO-DO.md` is the implementation plan. Read its "How to use this file" section before building a feature, and update it
  in the same commit. Mark finished features as done; never delete them.
- Every feature with something to see needs 1 or 2 screenshots from the running game, no more, saved in `Screenshots/`.
  Look at them before calling the feature done.
- Every feature shared between players must pass the two-instance sync test described in `TO-DO.md`.
- Always run tests and playtests without sound. The playtest runner already mutes the game. Run them without a window too, if
  that doesn't change what they check.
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

### Sharing `main`

Several agents work on this project at the same time, so `main` only moves forward, one finished feature at a time.

1. **Before starting:** look at `git worktree list` and at the other sessions (`ListAgents`). Tell those that work on this
   project which feature you take and which shared files you will touch, above all the ones that don't merge: scenes,
   prefabs, `.blend` files and `ProjectSettings`. Only one agent at a time changes each of those.
2. **Work on a branch of your own**, in a worktree if another agent is active. The main folder stays on `main`, clean.
3. **When the feature is done and its checks pass**, commit it and rebase the branch on `main`. If that brought in new
   commits, run the tests again. Solve conflicts in your branch, never on `main`. If one is in another agent's work, ask that
   agent. If a scene or a prefab made by code conflicts, take the one from `main` and rebuild it.
4. **Bring it to `main`** with `git merge --ff-only <branch>` in the main folder. If Git refuses, another agent was
   faster: go back to step 3. Don't touch changes in the main folder that aren't yours: ask whose they are.
5. **Tell the other agents** that `main` moved and which shared files changed, so they rebase soon.
6. **Push every 10 features.** Count the different feature numbers in `git log --oneline origin/main..main`. Whoever
   brings in the tenth one runs `git fetch`, checks that `origin/main` has nothing new, and pushes `main`. Push earlier only
   if Santiago asks.

Never force-push `main` or rewrite commits that are already on it.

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
