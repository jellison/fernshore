const search = document.querySelector('search');
const input = search.querySelector('input');
const results = document.getElementById('results');
const statusLine = search.querySelector('[role=status]');
const labels = {items: 'Item', creatures: 'Creature', building: 'Building', guides: 'Guide'};

function closeSearch() {
  results.hidden = true;
  statusLine.textContent = '';
}

function searchWiki() {
  const query = input.value.trim().toLowerCase();
  if (!query) return closeSearch();
  const words = query.split(/\s+/);
  function score(record) {
    const name = record.name.toLowerCase();
    if (name === query) return 100;
    if (name.startsWith(query)) return 90;
    if (name.includes(query)) return 80;
    const summary = (name + ' ' + record.use + ' ' + labels[record.group]).toLowerCase();
    const text = summary + ' ' + record.text.toLowerCase();
    if (!words.every(word => text.includes(word))) return 0;
    return 1 + words.filter(word => summary.includes(word)).length;
  }
  const matches = catalog.map(record => ({record, rank: score(record)}))
    .filter(hit => hit.rank).sort((a,b) => b.rank - a.rank);
  results.replaceChildren();
  statusLine.textContent = matches.length + ' search results';
  if (!matches.length) results.textContent = 'No matches. Try “timber” or “taming”.';
  for (const {record} of matches) {
    const link = document.createElement('a');
    const image = document.createElement('img');
    const group = document.createElement('small');
    link.href = record.url;
    image.src = 'assets/' + record.image;
    image.alt = '';
    group.textContent = labels[record.group];
    link.append(image, record.name, group);
    results.append(link);
  }
  results.scrollTop = 0;
  results.hidden = false;
}

search.hidden = false;
input.addEventListener('input', searchWiki);
input.addEventListener('focus', searchWiki);
input.addEventListener('click', searchWiki);
search.addEventListener('focusout', event => {
  if (!search.contains(event.relatedTarget)) closeSearch();
});
document.addEventListener('keydown', event => {
  if (event.key === '/' && !event.metaKey && !event.ctrlKey && event.target !== input) {
    event.preventDefault();
    input.focus();
    input.select();
  }
});
search.addEventListener('keydown', event => {
  if (event.key === 'Escape') {
    event.preventDefault();
    input.focus();
    closeSearch();
    input.select();
  } else if (!results.hidden) {
    if (event.key === 'Enter' && event.target === input) results.firstElementChild?.click();
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const target = event.target.closest('a');
      if (event.key === 'ArrowDown') (target?.nextElementSibling || results.firstElementChild)?.focus();
      else (target ? target.previousElementSibling || input : results.lastElementChild)?.focus();
    }
  }
});

const filters = document.querySelector('.filters');
if (filters) {
  filters.hidden = false;
  for (const button of filters.children) {
    button.addEventListener('click', () => {
      for (const option of filters.children) option.setAttribute('aria-pressed', option === button);
      const tag = button.textContent;
      for (const card of document.querySelectorAll('.card')) {
        card.hidden = tag !== 'All' && !card.dataset.tags.split(' ').includes(tag);
      }
    });
  }
}
