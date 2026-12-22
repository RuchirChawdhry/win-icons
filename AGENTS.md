# Desktop workflow

- Check git status and the current ticket. After compaction, continue from the latest docs/checkpoints entry and actual diff. Never repeat a build just to recover context.
- Implement one scoped change. Leave execution to the external Windows runner unless the user delegates it. Report unverified results honestly.
- Only the runner invokes Taskfile targets. Use task restore for dependency changes, task build for incremental Debug, task test or task smoke for existing binaries. Build once after changing inputs before trusting results.
- Reuse .artifacts slots. Never invoke raw compilers, override output paths, make scratch builds, clone test projects, isolate caches, clean, or change configuration to escape a failure.
- Busy runner? Wait. Locked file? Report path and PID. Failure? Preserve the first diagnostic and stop. Never kill unrelated processes. Release requires an explicit request.
- Keep work checkpoints in docs/checkpoints and record architectural decisions in docs/adr. Use conventional commits.

## Mandatory UI lookup

Before writing or changing UI code, read [RESOURCES.md](RESOURCES.md) and identify the target framework. Complete P0 and P1 for each affected control or behavior. Continue in order only while a requirement remains unmet.

1. **P0 — Native APIs.** Check built-in properties, content slots, commands, styles and window APIs. Prefer XAML composition. Never wrap a control just to forward its existing members.
2. **P1 — Official examples.** Run `winapp find-ui <control>` and inspect the closest relevant sample. For WPF, check Microsoft WPF-Samples directly. WinUI snippets do not establish WPF support. If the CLI is unavailable or returns no match, record that and consult the official samples directly.
3. **P2 — Toolkit.** Check applicable Microsoft extensions and Windows Community Toolkit controls. Treat Labs features as experimental.
4. **P3 — Packages.** Check established NuGet libraries for the target framework. Verify compatibility, maintenance and licensing before adding a dependency.
5. **P4 — Reference code.** Inspect a relevant implementation in a linked repository or production app. Verify its license before reusing code.
6. **P5 — Custom code.** Before implementing, state the specific behavior still missing, cite the alternatives checked and describe the smallest change that fills the gap.

Record the lookup in one line in the ticket or handoff. Include the query, source link, chosen API and reason. Reuse that evidence after compaction when the requirement and framework are unchanged.
