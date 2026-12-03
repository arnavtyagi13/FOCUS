import {readdir, readFile, realpath, stat} from 'node:fs/promises';
import {dirname, resolve, sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawnSync} from 'node:child_process';

async function filesIn(directory) {
  const entries = await readdir(directory, {withFileTypes: true});
  return (await Promise.all(entries.map(entry => {
    const path = resolve(directory, entry.name);
    return entry.isDirectory() ? filesIn(path) : [path];
  }))).flat();
}

/** Validate literal local references; computed paths still need integration tests. */
export async function checkExtensionAssets(directory) {
  const root = await realpath(directory);
  const files = await filesIn(root);
  async function requireAsset(from, reference) {
    if (!reference || reference.startsWith('#') || /^(?:[a-z][a-z\d+.-]*:|\/\/)/i.test(reference)) return;
    const path = decodeURIComponent(reference.split(/[?#]/)[0]);
    const target = resolve(path.startsWith('/') ? root : dirname(from), path.replace(/^\//, ''));
    if (!target.startsWith(root + sep)) throw new Error(`Asset escapes extension: ${reference}`);
    try {
      if (!(await realpath(target)).startsWith(root + sep) || !(await stat(target)).isFile()) throw new Error('Not a local file');
    } catch {
      throw new Error(`Missing or invalid asset ${reference} referenced by ${from}`);
    }
  }

  const manifestFile = resolve(root, 'manifest.json');
  const manifest = JSON.parse(await readFile(manifestFile, 'utf8'));
  const declared = [manifest.background.service_worker, manifest.options_page,
    ...manifest.content_scripts.flatMap(script => [...(script.js || []), ...(script.css || [])]),
    ...manifest.web_accessible_resources.flatMap(group => group.resources)];
  for (const asset of declared) await requireAsset(manifestFile, asset);

  for (const file of files) {
    if (!/\.(?:js|html)$/.test(file)) continue;
    const source = await readFile(file, 'utf8');
    const patterns = file.endsWith('.html') ? [/\b(?:src|href)\s*=\s*["']([^"']+)["']/g] : [
      /\b(?:import|export)\s+(?:[^;'"\n]*?\bfrom\s*)?["'](\.[^"']+)["']/g,
      /\bimport\s*\(\s*["'](\.[^"']+)["']\s*\)/g
    ];
    for (const pattern of patterns) for (const match of source.matchAll(pattern)) await requireAsset(file, match[1]);
    if (file.endsWith('.js')) for (const match of source.matchAll(/\bruntime\.getURL\(\s*["']([^"']+)["']/g))
      await requireAsset(manifestFile, match[1]);
  }
  return files;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const files = await checkExtensionAssets(fileURLToPath(new URL('../extension', import.meta.url)));
  for (const file of files.filter(path => path.endsWith('.js'))) {
    const result = spawnSync(process.execPath, ['--check', file], {encoding: 'utf8', windowsHide: true});
    if (result.status !== 0) throw new Error(result.stderr);
  }
  console.log('JavaScript syntax, manifest assets, local imports and HTML references passed.');
}
