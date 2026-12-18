# VR Escape Room

A multi-room VR Escape Room game built with **Unity 6 (URP)** and **XR Interaction Toolkit**, featuring interactive physics puzzles, atmospheric lighting, and full PC playtesting support via the XR Device Simulator.

## Tech Stack
- **Engine:** Unity `6000.3.10f1` (Universal Render Pipeline)
- **VR Framework:** OpenXR + XR Interaction Toolkit `3.3.2`
- **PC Testing:** XR Device Simulator

## Controls

### VR Controllers
- **Move / Turn:** Left & Right Thumbsticks
- **Grab (Flashlight, Lever, Paper, Door Handle):** Grip
- **Use / Press UI (Toggle Flashlight, Keypad Buttons):** Trigger

### PC Playtesting (XR Device Simulator)
- **Look Around:** Hold `Right Mouse Button` + Move Mouse
- **Move:** `W A S D`
- **Control Left / Right Hand:** Hold `Left Shift` (`T` toggle) / Hold `Space` (`Y` toggle)
- **Grab (Grip):** `G`
- **Trigger / Keypad Press:** `Left Mouse Button` (aim active hand ray at button)
- **Toggle Flashlight (when held):** `F` or `Left Mouse Button`

## Project Structure
- `Assets/Scenes/` — Main and individual room scenes
- `Assets/Prefabs/` — Modular room prefabs and interactive props
- `Assets/Scripts/` — Gameplay, VR interaction, audio, and puzzle controllers
- `Assets/Editor/` — Procedural asset, material, and room packaging editor tools
- `Assets/Materials/` & `Assets/Audio/` — Custom PBR textures, URP materials, and 3D spatial sound effects

## Getting Started
1. Clone the repository and open the project folder in **Unity `6000.3.10f1`**.
2. Open `Assets/Scenes/EscapeRoom_MainScene.unity`.
3. Press **Play** with a VR headset connected, or test directly on PC using the included **XR Device Simulator**.
