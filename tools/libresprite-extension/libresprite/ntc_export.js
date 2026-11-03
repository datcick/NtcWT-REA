///permission fs.read
///permission fs.write
///permission app.launch
/**
 * LibreSprite Script: Export PaiLung NTC (.MD / .WAC)
 * Launches native Machine Export & Pre-Flight Validation Studio.
 */
(function () {
  'use strict';

  // install_extension.bat fills this in with %APPDATA%\LibreSprite\scripts
  var SCRIPTS_DIR = '__NTC_SCRIPTS_DIR__';
  var LAUNCH_BAT = SCRIPTS_DIR + '\\gui\\launch_export.bat';
  var TEMP_PNG = SCRIPTS_DIR + '\\gui\\_active_canvas.png';

  var sprite = app.activeSprite;
  if (sprite) {
    try {
      sprite.saveAs(TEMP_PNG);
    } catch (e) {
      // User cancelled save dialog or already saved
    }
  }

  // Launch the GUI window without arguments in path
  app.launch(LAUNCH_BAT);
})();
