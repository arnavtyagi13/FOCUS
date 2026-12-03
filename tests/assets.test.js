import test from 'node:test';
import assert from 'node:assert/strict';
import {mkdir, mkdtemp, writeFile, rm} from 'node:fs/promises';
import {resolve, sep} from 'node:path';
import {checkExtensionAssets} from '../scripts/check.mjs';

test('asset validation catches missing imports, HTML resources and escaping paths', async () => {
  const parent = resolve('.test-output');
  await mkdir(parent, {recursive: true});
  const root = await mkdtemp(resolve(parent, 'assets-'));
  try {
    await writeFile(resolve(root, 'manifest.json'), JSON.stringify({
      background: {service_worker: 'worker.js'}, options_page: 'setup.html', content_scripts: [], web_accessible_resources: []
    }));
    await writeFile(resolve(root, 'worker.js'), "import {value} from './missing.js';");
    await writeFile(resolve(root, 'setup.html'), '<main>Ready</main>');
    await assert.rejects(checkExtensionAssets(root), /missing\.js/);
    await writeFile(resolve(root, 'missing.js'), 'export const value = 1;');
    await writeFile(resolve(root, 'setup.html'), '<script src="page.js"></script>');
    await assert.rejects(checkExtensionAssets(root), /page\.js/);
    await writeFile(resolve(root, 'page.js'), '');
    await checkExtensionAssets(root);
    await writeFile(resolve(root, 'worker.js'), "import '../outside.js';");
    await assert.rejects(checkExtensionAssets(root), /escapes extension/);
  } finally {
    if (root.startsWith(parent + sep)) await rm(root, {recursive: true, force: true});
  }
});
