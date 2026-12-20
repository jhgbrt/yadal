// Net.Code.ADONet playground: keeps the address in step with the editor and copies share links.
window.playground = {
  setQuery(query) {
    history.replaceState(null, "", location.pathname + query);
  },
  copy(text) {
    return navigator.clipboard.writeText(text);
  },
};
