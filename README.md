# Touch Grass: networks edition (טאץ' גראס: מהדורת רשתות)

A browser game for Tikshuv (11th grade), unit 7: Cisco equipment and IOS (lessons 23-26).
Play: https://tikshuvccna.github.io/touch-grass/ (Chrome or Edge on a computer).

## Credit
This is an adaptation of the finished Unity game **Touch Grass**, used with permission. The original creator built the hill,
grass, tools, hands, shop, opening drive and ending in two days with Claude Code. Thank you! Original assets:
3D models by Tripo P2, hands from WebXR Input Profiles (MIT, Amazon), arms from MakeHuman (CC0). Credits also appear in the game.

## What the networks edition adds
- The stall is a Cisco switch. Every new tool is bought by typing a real IOS command in a console
  (`enable`, `copy running-config startup-config`, `configure terminal`, `hostname`, `enable secret`, `interface vlan 1`, `ip address`, `no shutdown`).
- Lessons 23-26 (Hebrew, with checks and a quiz) unlock the bigger tools; each has a mini-game with three levels and prizes.
- A 12-minute session limit ("power cut", the switch reloads) sends the player to the next lesson.
- The ending asks the player to save the configuration before the computer shuts down.
- Web fixes: smaller textures, bundled fonts, a WebGL2 grass shader.

## Layout
- Unity 6000.5.6f1 project: `Assets`, `Packages`, `ProjectSettings`.
- Page layer: `Assets/WebGLTemplates/TikshuvGrass` (`tg/app.js` flow, `tg/console.js` IOS simulator, `tg/content.js` lessons, `tg/games.js` mini-games).
- Bridge: `Assets/Scripts/WebBridge.cs`, `Assets/Scripts/TouchGrassGame.Web.cs`, `Assets/Plugins/WebGL/TikshuvBridge.jslib`.
- Build: `Unity.exe -batchmode -nographics -projectPath . -buildTarget WebGL -executeMethod BuildGame.BuildWeb` -> `Builds/Web`, then copy to `docs/` (GitHub Pages).
- `tools/shrink_glb.py` shrinks model textures for the web.
