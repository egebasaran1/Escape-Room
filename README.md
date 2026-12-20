# VR Escape Room

A 4-chamber **Virtual Reality Escape Room** game built with **Unity 6 (URP Forward+)**, **OpenXR**, and **XR Interaction Toolkit**, featuring physical VR interactions, animated VR hands, bilingual (TR/EN) World-Space UI, a full save/resume system, custom procedural 3D assets & PBR textures, and seamless PC playtesting support via the XR Device Simulator.

---

## Tech Stack
- **Engine:** Unity `6000.3.10f1` (Universal Render Pipeline `17.3.0`, Forward+, 2x MSAA, Half-Res SSAO)
- **VR Framework:** OpenXR `1.16.1` · XR Interaction Toolkit `3.3.2` · XR Hands `1.7.3` · XR Plugin Management `4.7.0`
- **Target Hardware:** PCVR via OpenXR (tested for **HTC VIVE Focus Vision**, Meta Quest Link, Valve Index, HTC Vive)
- **PC Playtesting:** XR Device Simulator (auto-disabled automatically when a real VR headset is detected)

---

## Game Flow & Chambers

1. **Main Lobby (`MainMenu.unity`)**
   - Clinical test cell with an observation glass window overlooking two lab doctors, monitors, server racks, and custom laboratory lighting fixtures.
   - Translucent World-Space VR menu with **Start / Continue**, **How to Play**, **Settings** (TR/EN language, Snap/Smooth Turn, master volume), and **Quit**.
2. **Chamber 01 — Laser & Sequence Room (`RoomOne_Root`)**
   - Solve the interactive button sequence puzzle, teleport across the laser barrier, and exit through the automatic door.
3. **Chamber 02 — Darkness & Keypad Room (`RoomThree_Root`)**
   - Navigate a pitch-black corridor using a grabbable VR flashlight, pull the hidden clue lever to reveal the 4-digit PIN, and unlock the hinged exit door via the keypad.
4. **Chamber 03 — Zigzag Track & Shape Matching (`RoomFive_Root`)**
   - Guide the mechanical rod through the wall-mounted zigzag track to release 4 shape blocks from ceiling dispensers, then socket each shape into its matching wall receptacle.
5. **Chamber 04 — Well Climb & Basketball Arena (`Room_2`)**
   - Climb out of the brick well via physical VR climbing rungs (triggering a 10-blade mechanical iris cover that seals the well behind you), retrieve the key from the illuminated pedestal to unlock the cabinet, and sink 3 shots into a horizontal rail-mounted hoop (**Center → Left → Right**) to extend the telescopic bridge and unlock the exit door.
6. **Final Exit Corridor (`EndGame_Room`)**
   - The exit door automatically closes and locks behind you as you enter the final corridor overlooking a moonlit pine forest diorama with 3D proximity ambient audio, presenting your frozen completion time and replay options.

---

## Key Features
- **Animated VR Hands (`VRHandAnimator`):** Responsive skin-tone VR hands driven by Grip (fist) and Trigger (index pinch/press).
- **Full Save & Resume System (`VRGameSaveManager`):** Pause at any time to return to the Main Menu and resume seamlessly from your exact room, floor position, and puzzle progress across all 4 chambers (doors, iris cover, levers, zigzag track, sockets, hoop stage, and elapsed timer).
- **Bilingual UI (TR / EN):** Live-switching Turkish & English support across Main Menu, Pause Menu, In-Room Digital Info Boards, and Win Screen.
- **VR Performance Optimized:** Forward+ rendering, baked Occlusion Culling in `GameScene`, minimized real-time shadow maps, 2x MSAA, half-res SSAO, and automatic `XR Device Simulator` guard (`VRDeviceSimulatorAutoGuard`).

---

## Controls

### VR Controllers
- **Move / Turn:** Left Thumbstick (Move) · Right Thumbstick Left/Right (Snap or Smooth Turn)
- **Teleport:** Right Thumbstick Forward (aim arc & release)
- **Grab / Climb (Flashlight, Key, Basketball, Lever, Rungs, Shapes):** Grip
- **Use / Interact / Press UI (Flashlight Toggle, Buttons, Keypad):** Trigger
- **Pause Menu:** Menu Button (Left Controller)

### PC Playtesting (XR Device Simulator)
- **Look Around:** Hold `Right Mouse Button` + Move Mouse
- **Move:** `W A S D`
- **Control Left / Right Hand:** Hold `Left Shift` (`T` toggle) / Hold `Space` (`Y` toggle)
- **Grab (Grip):** `G`
- **Trigger / Press UI / Keypad:** `Left Mouse Button`
- **Toggle Flashlight / Throw Basketball (when held):** `F`
- **Pause Menu:** `M` or `Tab`

---

## Project Structure
- `Assets/Scenes/` — `MainMenu.unity` (Lobby) and `GameScene.unity` (Full 4-Chamber Escape Room + Final Corridor)
- `Assets/Prefabs/` — Modular chamber prefabs (`RoomOne_Root`, `RoomThree_Root`, `RoomFive_Root`, `Room_2`, `EndGame_Room`), VR UI prefabs, and interactive props
- `Assets/Scripts/` — Puzzle controllers, VR climbing & throwing mechanics, animated hands, audio, and UI/Save managers (`Assets/Scripts/UI/`)
- `Assets/Models/` & `Assets/Materials/` — Custom 3D architectural/prop meshes, procedural PBR textures, and URP materials
- `Assets/Audio/` — Spatial 3D ambient tracks and interaction sound effects
- `Assets/Editor/` — Occlusion Culling setup and scene packaging utilities

---

## Getting Started
1. Clone the repository and open the project in **Unity `6000.3.10f1`**.
2. Open `Assets/Scenes/MainMenu.unity` (Build Index `0` → transitions into `Assets/Scenes/GameScene.unity`, Build Index `1`).
3. Press **Play**:
   - **With a VR Headset (PCVR / OpenXR):** Connect your headset via VIVE Hub / SteamVR / Quest Link and play directly — the simulator disables itself automatically.
   - **On PC without VR:** Test directly with keyboard & mouse using the built-in **XR Device Simulator**.
