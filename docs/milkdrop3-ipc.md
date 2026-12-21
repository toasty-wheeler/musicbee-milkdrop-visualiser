# MilkDrop 3.37 ↔ MilkPanel protocol (reverse-engineered)

Worked out from the disassembly of `MilkDrop 3.exe` 3.37 (x64, MD5 BE7E7BA1…) and `MilkPanel.exe`, and checked against a running copy. MilkDrop3 is BSD-3 licensed, but the 3.37 source isn't published; the public source on GitHub stops at 3.0. Addresses below are RVAs in 3.37 and will change between versions.

## Shared memory
MilkDrop creates four named file mappings at startup (`sub_17154`). Each one is guarded by a mutex named `<name>_MTX` (CreateMutexA, `sub_174cc`).

| Name | Size | Direction | Purpose |
|---|---|---|---|
| `XMD3X` | 0x400 | panel → MilkDrop | Text commands (below). |
| `XMD3CDX` | 0x8000 | panel → MilkDrop | Large text payload (preset code and shaders) used by `R1`–`R5`. |
| `MD3PANEL` | 0x400 | MilkDrop → panel | Path of the current preset (UTF-8), updated by LoadPreset (`sub_5201c`). |
| `MD3PNCMD` | 0x400 | MilkDrop → panel | Status: `START`, `STOP`, `"%s\|%s"`. |

**Event:** `XMD3X_EVT` (auto-reset, created by MilkDrop). A MilkDrop thread (`sub_1429c`) waits on it. When the first byte of `XMD3X` is non-zero, it runs `sub_18678(text)` and then zeroes the block.

**Sending a command:** lock `XMD3X_MTX`, write zero-terminated UTF-8 into `XMD3X`, unlock, then `SetEvent(XMD3X_EVT)`.

**Status updates:** MilkDrop writes `MD3PANEL` and `MD3PNCMD` only while its "panel connected" flag (`0x14d3a0`) is 1. MilkDrop sets the flag at startup only if `FindWindowA(NULL,"MilkPanel")` succeeds; otherwise send `X1` to set it and `X0` to clear it.

## Command format
The first two characters are the code, compared as `(c0<<8)|c1`. Any argument starts at offset 3, after a separator character. The handlers are listed in milkdrop3-command-handlers.txt.

| Code | Effect |
|---|---|
| `X1` / `X0` | Panel connected on / off. `X1` publishes `START` and the current preset. |
| `L1` / `L0` | Preset lock on / off (shows "Preset Locked!"). |
| `R1` `R2` `R3` `R4` `R5` | Take a code or shader block from `XMD3CDX` and recompile. This is MilkPanel's live preset editor. |
| `R9 <file>` | `CState::Import(file, flags=2)`: imports a preset file's motion section into the current preset. It is not a full load. |
| `RL`, `S0`, `SN`, `SV`, `ST` | Small actions (reload, reset, …), not fully decoded. |
| `CL <args>` / `CB <args>` | RGB colour mode / brightness mode, injected into the comp shader. |
| `FX <n>` | Comp effects (multiplicate, split, zoom, shadows, rainbow, blow, …). |
| `S*`, `W*`, `V*`, `X[ZWR]`, `SP a\|b` | Numeric parameter setters: waveform, motion, options. |

**No command loads a preset by file name.** The protocol is for live editing.

## What does work for switching presets
Posting keyboard messages to MilkDrop's `Direct3DWindowClass` window works across processes. This was verified with `MD3PANEL` after `X1`:
- `WM_KEYDOWN VK_SPACE` (plus `WM_KEYUP`) moves to the next preset (soft transition).
- `WM_CHAR 'h'` does a hard cut to a random preset.
- `WM_CHAR backspace` did **not** go back.

A preset loads at startup from `StartPreset=` in `settings.ini`.
