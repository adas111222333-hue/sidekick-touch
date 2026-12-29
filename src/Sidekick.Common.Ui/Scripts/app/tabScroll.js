// Another tab is another page, so it starts at its top. The web view keeps the old place otherwise, even when the new page ends before it.
document.addEventListener('click', event => {
    const tab = event.target.closest?.('.sticky .segments button');
    if (tab && !tab.classList.contains('is-on')) tab.closest('.overflow-y-auto')?.scrollTo({ top: 0, behavior: 'instant' });
}, true);
