// Net.Code.ADONet documentation: theme, navigation drawer, copy buttons, code tabs, table of contents and search.
(() => {
  const root = document.body.dataset.root || "";
  const $ = (selector, scope = document) => scope.querySelector(selector);
  const $$ = (selector, scope = document) => [...scope.querySelectorAll(selector)];

  // Theme.
  $(".theme-toggle")?.addEventListener("click", () => {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    document.documentElement.dataset.theme = next;
    localStorage.setItem("theme", next);
  });

  // Navigation drawer on narrow screens.
  const menu = $(".menu");
  menu?.addEventListener("click", () => {
    const open = document.body.classList.toggle("nav-open");
    menu.setAttribute("aria-expanded", String(open));
  });
  $(".sidebar-panel")?.addEventListener("click", event => {
    if (event.target.closest("a")) document.body.classList.remove("nav-open");
  });
  $("[aria-current='page']", $(".sidebar-panel") ?? document)?.scrollIntoView({ block: "center" });

  // Copy buttons.
  document.addEventListener("click", async event => {
    const button = event.target.closest(".copy");
    if (!button) return;
    const block = button.closest(".code-block, .install");
    const code = $("code", block)?.innerText ?? "";
    try {
      await navigator.clipboard.writeText(code);
      button.textContent = "Copied";
      button.classList.add("done");
      setTimeout(() => { button.textContent = "Copy"; button.classList.remove("done"); }, 1600);
    } catch { /* clipboard refused; the code stays selectable */ }
  });

  // Consecutive code blocks with a tab name become one tabbed block; the choice is remembered across pages.
  const wanted = localStorage.getItem("code-tab");
  for (const first of $$(".code-block[data-tab]")) {
    if (first.closest(".code-tabs")) continue;
    const group = [first];
    let next = first.nextElementSibling;
    while (next?.matches(".code-block[data-tab]")) { group.push(next); next = next.nextElementSibling; }
    if (group.length < 2) continue;
    const tabs = document.createElement("div");
    tabs.className = "code-tabs";
    const list = document.createElement("div");
    list.setAttribute("role", "tablist");
    tabs.append(list);
    first.before(tabs);
    const select = name => group.forEach((block, i) => {
      const on = block.dataset.tab === name;
      block.hidden = !on;
      list.children[i].setAttribute("aria-selected", String(on));
    });
    for (const block of group) {
      const button = document.createElement("button");
      button.type = "button";
      button.setAttribute("role", "tab");
      button.textContent = block.dataset.tab;
      button.addEventListener("click", () => {
        localStorage.setItem("code-tab", block.dataset.tab);
        $$(".code-tabs").forEach(t => t.dispatchEvent(new CustomEvent("choose", { detail: block.dataset.tab })));
      });
      list.append(button);
      tabs.append(block);
    }
    tabs.addEventListener("choose", e => { if (group.some(b => b.dataset.tab === e.detail)) select(e.detail); });
    select(group.some(b => b.dataset.tab === wanted) ? wanted : group[0].dataset.tab);
  }

  // Heading anchors.
  for (const heading of $$(".prose :is(h2, h3, h4)[id]")) {
    const link = document.createElement("a");
    link.className = "anchor";
    link.href = "#" + heading.id;
    link.setAttribute("aria-label", "Link to this section");
    link.textContent = "#";
    heading.append(link);
  }

  // Highlight the table of contents entry for the section in view.
  const tocLinks = $$(".toc a");
  if (tocLinks.length) {
    const targets = tocLinks.map(a => document.getElementById(decodeURIComponent(a.hash.slice(1)))).filter(Boolean);
    const update = () => {
      let current = targets[0];
      for (const target of targets) if (target.getBoundingClientRect().top < 120) current = target;
      tocLinks.forEach(a => a.classList.toggle("active", current && a.hash === "#" + current.id));
    };
    addEventListener("scroll", update, { passive: true });
    update();
  }

  // Search, over an index the build writes (search.json): titles, headings and page text.
  const dialog = $("dialog.search");
  const input = $("input", dialog);
  const results = $(".search-results", dialog);
  const empty = $(".search-empty", dialog);
  let index = null;
  let selected = 0;

  const open = () => {
    if (!dialog.open) dialog.showModal();
    input.select();
    if (!index) fetch(root + "search.json").then(r => r.json()).then(data => { index = data; render(); }).catch(() => {});
  };
  $(".search-open")?.addEventListener("click", open);
  document.addEventListener("keydown", event => {
    const typing = /^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement?.tagName ?? "");
    if ((event.key === "/" && !typing) || (event.key === "k" && (event.ctrlKey || event.metaKey))) {
      event.preventDefault();
      open();
    }
  });
  dialog?.addEventListener("click", event => { if (event.target === dialog) dialog.close(); });

  const escapeHtml = text => text.replace(/[&<>"]/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
  const mark = (text, terms) => {
    let html = escapeHtml(text);
    for (const term of terms) html = html.replace(new RegExp("(" + term.replace(/[.*+?^${}()|[\]\\]/g, "\\$&") + ")", "gi"), "<mark>$1</mark>");
    return html;
  };

  function search(query) {
    const terms = query.toLowerCase().split(/\s+/).filter(t => t.length > 0);
    if (!terms.length || !index) return [];
    const hits = [];
    for (const page of index) {
      const title = page.t.toLowerCase();
      const text = page.x.toLowerCase();
      let score = 0;
      let anchor = null;
      let ok = true;
      for (const term of terms) {
        let s = 0;
        if (title.includes(term)) s += title.startsWith(term) ? 30 : 20;
        for (const [heading, id] of page.h) {
          if (heading.toLowerCase().includes(term)) { s += 8; anchor ??= { heading, id }; }
        }
        const count = text.split(term).length - 1;
        s += Math.min(count, 10);
        if (s === 0) { ok = false; break; }
        score += s;
      }
      if (!ok) continue;
      const at = text.indexOf(terms[0]);
      const start = Math.max(0, at - 60);
      const snippet = (start > 0 ? "…" : "") + page.x.slice(start, start + 170) + "…";
      hits.push({ page, score: score * (page.w ?? 1), anchor, snippet });
    }
    return hits.sort((a, b) => b.score - a.score).slice(0, 12).map(hit => ({ ...hit, terms }));
  }

  function render() {
    const hits = search(input.value.trim());
    selected = 0;
    results.innerHTML = hits.map((hit, i) => {
      const href = root + hit.page.u + (hit.anchor ? "#" + hit.anchor.id : "");
      const where = hit.anchor ? hit.anchor.heading : hit.page.s;
      return `<li role="option" aria-selected="${i === 0}"><a href="${escapeHtml(href)}"><span class="title">${mark(hit.page.t, hit.terms)}</span><span class="where">${escapeHtml(where)}</span><span class="snippet">${mark(hit.snippet, hit.terms)}</span></a></li>`;
    }).join("");
    empty.hidden = hits.length > 0 || input.value.trim().length === 0;
  }

  input?.addEventListener("input", render);
  input?.addEventListener("keydown", event => {
    const items = $$("li", results);
    if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      if (!items.length) return;
      items[selected]?.setAttribute("aria-selected", "false");
      selected = (selected + (event.key === "ArrowDown" ? 1 : items.length - 1)) % items.length;
      items[selected].setAttribute("aria-selected", "true");
      items[selected].scrollIntoView({ block: "nearest" });
    } else if (event.key === "Enter") {
      event.preventDefault();
      const link = $("a", items[selected]);
      if (link) location.href = link.href;
    }
  });
})();
