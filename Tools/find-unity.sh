#!/usr/bin/env bash
# Prints the path of the Unity executable: the Unity Hub installation of the version that Client uses. Prints nothing when it is not installed.
CLIENT_DIR="$(cd "$(dirname "$0")/../Client" && pwd)"
version="$(sed -n 's/^m_EditorVersion: //p' "$CLIENT_DIR/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
for candidate in \
  "/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity" \
  "/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe" \
  "$HOME/Unity/Hub/Editor/$version/Editor/Unity"; do
  if [ -x "$candidate" ]; then echo "$candidate"; exit; fi
done
