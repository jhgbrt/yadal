const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');

let data = null;
let held = false;
let failWrite = false;
const navigator = {
  locks: { request: async (_name, _options, callback) => {
    if (held) return callback(null);
    held = true;
    try { await callback({}); } finally { held = false; }
  } },
  storage: { getDirectory: async () => ({ getFileHandle: async (_name, options) => {
    if (data === null && !options?.create) throw Object.assign(new Error('missing'), { name: 'NotFoundError' });
    return {
      getFile: async () => ({ arrayBuffer: async () => Uint8Array.from(data).buffer }),
      createWritable: async () => {
        let next;
        return {
          write: async bytes => { if (failWrite) throw new Error('quota'); next = Array.from(bytes); },
          close: async () => { data = next; },
          abort: async () => {}
        };
      }
    };
  } }) }
};
const context = { window: {}, navigator, Uint8Array, setTimeout, btoa: s => Buffer.from(s, 'binary').toString('base64') };
vm.runInNewContext(fs.readFileSync('wwwroot/js/storage.js', 'utf8'), context);
const storage = context.window.spikeStorage;
(async () => {
  assert.equal(await storage.acquire(), true);
  assert.equal(await storage.acquire(), false);
  assert.equal(await storage.load(), null);
  await storage.save(new Uint8Array([1, 2, 3]));
  assert.deepEqual(Array.from(Buffer.from(await storage.load(), 'base64')), [1, 2, 3]);
  failWrite = true;
  await assert.rejects(storage.save(new Uint8Array([4])), /quota/);
  assert.deepEqual(Array.from(Buffer.from(await storage.load(), 'base64')), [1, 2, 3]);
  storage.release();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(await storage.acquire(), true);
  storage.release();
  console.log('Mock storage checks passed');
})().catch(error => { console.error(error); process.exitCode = 1; });
