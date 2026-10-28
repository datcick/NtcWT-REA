try {
  console.log('Testing Dialog constructor:');
  var d = new Dialog('My Title');
  console.log('d:', typeof d, d);
} catch (e) {
  console.log('Dialog constructor error:', e.name, e.message, e.stack);
}