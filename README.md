# Unity Editor Tools
## Git hard pull
Tools → Cometores → Git Hard Pull
- Performs hard reset to `origin/<current-branch>`
- Removes all local changes (modified, staged, untracked)

## Scene Switcher
Adds a dropdown to Unity near the play button.

## Installation
Add to your `Packages/manifest.json`:

```json
{
  "dependencies": {
    "com.cometores.unity.editor-tools": "https://github.com/cometores/unity-editor-tools.git#upm"
  }
}
```