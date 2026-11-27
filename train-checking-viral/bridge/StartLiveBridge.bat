@echo off
title GTA V Train Checking - Sky & Stream Bridge
cd /d "%~dp0"
echo Starting Live Bridge at http://127.0.0.1:8765 ...
echo Open http://127.0.0.1:8765 in your browser after startup.
start "" http://127.0.0.1:8765
python live_bridge.py
pause
