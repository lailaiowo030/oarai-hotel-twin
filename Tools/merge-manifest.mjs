// Merges the packages this project needs into Packages/manifest.json (keeps Unity's own entries).
// Usage: node Tools/merge-manifest.mjs <projectDir>
import fs from 'fs'; import path from 'path';
const dir = process.argv[2] || process.cwd();
const file = path.join(dir, 'Packages', 'manifest.json');
const m = JSON.parse(fs.readFileSync(file, 'utf8'));
const want = {
  'com.unity.render-pipelines.universal': '17.3.0',
  'com.unity.shadergraph': '17.3.0',
  'com.unity.inputsystem': '1.20.2',
  'com.unity.cinemachine': '3.1.8',
  'com.unity.ai.navigation': '2.0.17',
  'com.unity.addressables': '2.10.3',
  'com.unity.probuilder': '6.1.4',
  'com.unity.test-framework': '1.6.0',
  'com.unity.ugui': '2.0.0',
  'com.unity.modules.physics': '1.0.0',
  'com.unity.modules.ai': '1.0.0',
  'com.unity.modules.animation': '1.0.0',
  'com.unity.modules.particlesystem': '1.0.0',
  'com.unity.modules.uielements': '1.0.0',
  'com.unity.modules.ui': '1.0.0',
  'com.unity.modules.unitywebrequest': '1.0.0',
  'com.unity.modules.imageconversion': '1.0.0',
  'com.unity.modules.screencapture': '1.0.0',
  'com.unity.modules.audio': '1.0.0',
  'com.unity.modules.jsonserialize': '1.0.0',
};
const drop = ['com.unity.visualscripting', 'com.unity.collab-proxy', 'com.unity.multiplayer.center', 'com.unity.timeline'];
const core = new Set(['com.unity.test-framework', 'com.unity.ugui', 'com.unity.render-pipelines.universal', 'com.unity.shadergraph']);
for (const [k, v] of Object.entries(want)) {
  if (core.has(k) && m.dependencies[k]) continue;   // keep the editor's own version of core packages
  m.dependencies[k] = v;
}
for (const k of drop) delete m.dependencies[k];
m.dependencies = Object.fromEntries(Object.entries(m.dependencies).sort(([a], [b]) => a.localeCompare(b)));
m.testables = Array.from(new Set([...(m.testables || [])]));
fs.writeFileSync(file, JSON.stringify(m, null, 2) + '\n');
console.log('manifest updated:', Object.keys(m.dependencies).length, 'packages');
