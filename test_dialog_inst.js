console.log('app.createDialog:', app.createDialog);
console.log('typeof Dialog:', typeof Dialog);
try {
  var d1 = app.createDialog();
  console.log('d1:', d1);
} catch(e) {
  console.log('d1 err:', e.message);
}
try {
  var d2 = new Dialog();
  console.log('d2:', d2);
} catch(e) {
  console.log('d2 err:', e.message);
}