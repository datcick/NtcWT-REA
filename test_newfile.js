console.log('typeof app.command.NewFile:', typeof app.command.NewFile);
try {
  app.command.NewFile({ width: 100, height: 60 });
  console.log('NewFile called! activeSprite:', app.activeSprite ? app.activeSprite.width : 'none');
} catch(e) {
  console.log('NewFile error:', e);
}