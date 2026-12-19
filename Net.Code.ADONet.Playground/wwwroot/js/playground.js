// Net.Code.ADONet playground: keeps the address in step with the editor, copies share links and switches the theme
// like the documentation site does.
window.playground = {
  setQuery(query) {
    history.replaceState(null, "", location.pathname + query);
  },
  copy(text) {
    return navigator.clipboard.writeText(text);
  },
  toggleTheme() {
    const next = document.documentElement.dataset.theme === "light" ? "dark" : "light";
    document.documentElement.dataset.theme = next;
    localStorage.setItem("theme", next);
  },
};
