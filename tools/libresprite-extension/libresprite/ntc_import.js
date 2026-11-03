///permission fs.read
///permission fs.write
///permission app.launch
/**
 * LibreSprite Script: Import PaiLung NTC (.MD / .WAC)
 * Opens native file browser to convert and import .MD files into LibreSprite.
 */
(function () {
  'use strict';

  // install_extension.bat fills this in with %APPDATA%\LibreSprite\scripts
  var SCRIPTS_DIR = '__NTC_SCRIPTS_DIR__';
  var LAUNCH_BAT = SCRIPTS_DIR + '\\gui\\launch_import.bat';
  app.launch(LAUNCH_BAT);
})();
