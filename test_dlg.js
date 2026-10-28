try {
  var dlg = new Dialog('PaiLung NTC Exporter');
  console.log('Dialog created:', dlg.title);
  dlg.addLabel('Pattern:');
  dlg.addEntry('patternName', 'TEST.MD');
  dlg.addBreak();
  dlg.addLabel('Mode:');
  dlg.addIntEntry('mode', 1);
  dlg.addButton('exportBtn', 'Export');
  console.log('dlg.get(patternName):', dlg.get('patternName'));
} catch (e) {
  console.log('Error:', e.message, e.stack);
}