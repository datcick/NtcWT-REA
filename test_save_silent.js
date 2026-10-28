console.log('Testing sprite.save:');
try {
  app.command.NewFile({ width: 16, height: 16, ui: false });
  var s = app.activeSprite;
  if (s) {
    s.filename = 'test_silent_save.png';
    s.save();
    console.log('Saved silently!');
  }
} catch (e) {
  console.log('Error:', e);
}