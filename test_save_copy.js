try {
  app.command.NewFile({ width: 20, height: 20, ui: false });
  if (app.activeSprite) {
    app.command.SaveFileCopyAs({ filename: 'test_copy.png', ui: false });
    console.log('SaveFileCopyAs with ui:false succeeded!');
  }
} catch (e) {
  console.log('Error:', e);
}