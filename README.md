# DailyPulse Widget

A lightweight, native Windows desktop widget for tracking daily habits and one-time tasks with automatic midnight refresh, streak tracking, activity calendar, and bunked-days history.

## Features
- **Floating Desktop Widget**: Frameless dark-glass card, draggable anywhere on screen, remembers position, collapsible to a compact status pill, and toggleable **Always on Top** (`PIN`).
- **Daily & One-Time Tasks**:
  - **DAILY**: Automatically resets to unchecked at midnight (or when you next open the widget), while tracking per-task streaks.
  - **ONCE**: Stays until checked off, then archives into your history at the next daily refresh.
  - Click any task's `DAILY` / `ONCE` badge anytime to switch its mode.
- **Activity & Streaks**:
  - **Streak**: Consecutive days with 100% of daily tasks completed.
  - **Continuing**: Total days since you started tracking + consistency percentage and best streak.
  - **Calendar Heatmap**: Monthly view color-coded by **Done** (green), **Partial** (amber), and **Bunked** (red). Click any date to see which tasks were completed or missed.
- **Bunked Days Log**: Dedicated **Bunked** tab listing every past day where 0 daily tasks were completed, along with what was skipped.
- **System Tray & Auto-Start**: Hides cleanly to the system tray (green check icon) and includes a **Start with Windows** toggle.

## Data Storage
All tasks, settings, and daily activity history are stored locally in:
`%LocalAppData%\DailyPulseWidget\data.json` (with automatic `.bak` backup).

## Build from Source
Requires Windows with .NET Framework 4.x (built-in on Windows 10/11 — no extra SDKs needed):
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
