const fs = require('fs');
const path = require('path');
const vm = require('vm');
const html = fs.readFileSync(path.join(__dirname, '..', 'grimoire-maquette.html'), 'utf8');
const scripts = [...html.matchAll(/<script>([\s\S]*?)<\/script>/g)].map(match => match[1]);
console.log('inline scripts:', scripts.length);
scripts.forEach((code, index) => {
  new vm.Script(code, { filename: 'inline-' + index + '.js' });
  const names = [...code.matchAll(/^(?:function|const|let)\s+([A-Za-z0-9_$]+)/gm)].map(match => match[1]);
  const duplicates = names.filter((name, i) => names.indexOf(name) !== i);
  console.log('script', index, 'syntax OK; length', code.length, '; duplicate top-level declarations:', JSON.stringify([...new Set(duplicates)]));
});
console.log('external resources:', (html.match(/(?:src|href)\s*=\s*["']https?:/gi) || []).length);
