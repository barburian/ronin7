---
name: test-gate
description: "Run Ronin7's EditMode test gate (and PlayMode when asked) correctly, whether the Unity editor is open or closed, and report pass/fail/skip against the baseline. Use before committing C# changes, at phase/export gates, or whenever asked to run the tests or 'the gate'."
---

# Test gate

**Baseline** (keep in sync with `Project/Docs/Roguelike-Roadmap.md`): EditMode **2183/0/0**, PlayMode **22/22**
(as of v0.16.1, 2026-12-22, replacement enemies after `71721b01`; PlayMode last run at `d700b56b`). The gate passes only if it's all green with **0 skips**, and the count has
not dropped below the baseline without a reason.

## 1. Is the editor open?

`Get-Process Unity -ErrorAction SilentlyContinue` or check `Project/Temp/UnityLockfile`.
Batch mode **silently fails on a locked project** (exits 1 right after "Successfully changed project path").

## 2a. Editor open: drive it, don't close it

1. Save any dirty open scenes first, or `tests-run` aborts. Don't save a scene with a posed camera
   (see `quest-render-check`).
2. `ai-game-developer` `tests-run` with `{"testMode":"EditMode","includeStacktrace":true}`.
   It also runs PlayMode with the editor open.
3. If it claims compile errors that you don't believe: `EditorUtility.scriptCompilationFailed` can be
   stale after a Bee crash. Force `CompilationPipeline.RequestScriptCompilation()` via `script-execute`
   (**never** `CleanBuildCache`, it exhausts the paging file), then re-check.
4. The console under-reports compile errors. The real source is `Project/Logs/Editor.log`; grep it for `error CS`.
5. "Token expired" from the MCP: retry the same call. If `ai-game-developer` shows no engine, use
   `unity-mcp` (`Unity_RunCommand` with `TestRunnerApi`; skip `result.Test.IsSuite` or suites double-count).
   PlayMode does NOT work through a hand-rolled TestRunnerApi call, so close the editor and use 2b.

## 2b. Editor closed: batch mode

```
"C:\Program Files\Unity\Hub\Editor\6000.5.0f1\Editor\Unity.exe" -runTests -batchmode -projectPath "D:\ronin7\Project" -testPlatform EditMode -testResults "D:\ronin7\Project\res.xml"
```

The launcher returns early on Windows. Ignore its exit code and wait (hard limit ~15 min) for
`res.xml` to appear, then read the `total/passed/failed/skipped` attributes on `<test-run>`.
PlayMode: same with `-testPlatform PlayMode` (needs a graphics device).

## 3. Clean up

PlayMode runs rewrite `ProjectSettings/QualitySettings.asset` (antiAliasing 0 -> 4) and the TMP
`LiberationSans SDF - Fallback.asset`. `git checkout` those if this run caused the change. Delete `res.xml`.

## Common test-writing traps

- Unity fails a test on any unexpected `Debug.LogError`: use `LogAssert.Expect`.
- `Object.Destroy` is a no-op in edit mode, and `SetActive` doesn't run `Awake` there.
- `internal` is only visible to `Ronin7.Tests.EditMode`, not to other runtime assemblies.
- Don't assert `Time.fixedDeltaTime` tighter than ~1.5e-8.

## Report

`EditMode X/Y/Z (pass/fail/skip) vs baseline 1968/0/0`, the failing test names with first error line,
and which path ran it (MCP or batch). If the count rose, say so: the baseline needs bumping.
