// This spike stores complete, closed SQLite database snapshots in OPFS. It is not an SQLite OPFS VFS.
window.spikeStorage = (() => {
  const filename = 'yadal-sqlite-spike.db';
  let release;
  async function acquire() {
    if (!navigator.storage?.getDirectory || !navigator.locks) throw new Error('OPFS and Web Locks are required.');
    let respond;
    const result = new Promise(resolve => respond = resolve);
    navigator.locks.request('yadal-sqlite-spike', { ifAvailable: true }, async lock => {
      if (!lock) { respond(false); return; }
      respond(true);
      await new Promise(resolve => release = resolve);
    }).catch(error => respond(false));
    return await result;
  }
  async function load() {
    try {
      const directory = await navigator.storage.getDirectory();
      const handle = await directory.getFileHandle(filename);
      const bytes = new Uint8Array(await (await handle.getFile()).arrayBuffer());
      let binary = '';
      for (let i = 0; i < bytes.length; i += 32768)
        binary += String.fromCharCode(...bytes.subarray(i, i + 32768));
      return btoa(binary);
    } catch (e) {
      if (e.name === 'NotFoundError') return null;
      throw e;
    }
  }
  async function save(bytes) {
    const directory = await navigator.storage.getDirectory();
    const handle = await directory.getFileHandle(filename, { create: true });
    const writable = await handle.createWritable();
    try { await writable.write(bytes); await writable.close(); }
    catch (error) { await writable.abort(); throw error; }
  }
  function download(bytes) {
    const url = URL.createObjectURL(new Blob([bytes], { type: 'application/vnd.sqlite3' }));
    const a = document.createElement('a'); a.href = url; a.download = filename; a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return { acquire, load, save, download, release: () => release?.() };
})();
