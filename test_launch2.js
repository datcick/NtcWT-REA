console.log('Testing app.launch...');
try {
  app.launch('cmd.exe');
  console.log('app.launch returned');
} catch(e) {
  console.log('launch error:', e);
}