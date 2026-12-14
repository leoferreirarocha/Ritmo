const paths = {
  shuffle:'<path d="M3 6h2c5 0 8 12 13 12h3m-3-3 3 3-3 3M3 18h2q2 0 5-4m4-5q2-3 4-3h3m-3-3 3 3-3 3"/>',
  sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1.4 1.4m11.2 11.2L19 19M5 19l1.4-1.4M17.6 6.4 19 5"/>',
  moon:'<path d="M21 13a9 9 0 0 1-10-10A9.2 9.2 0 1 0 21 13Z"/>',
  bell:'<path d="M5 10a7 7 0 0 1 14 0c0 4 2 5 2 7H3c0-2 2-3 2-7M10 20q2 3 4 0"/>',
  globe:'<circle cx="12" cy="12" r="9.5"/><ellipse cx="12" cy="12" rx="4.3" ry="9.5"/><path d="M3 12h18"/>',
  tiles:'<rect x="3" y="3" width="7" height="7" rx="1.7"/><rect x="14" y="3" width="7" height="7" rx="1.7"/><rect x="3" y="14" width="7" height="7" rx="1.7"/><rect x="14" y="14" width="7" height="7" rx="1.7"/>',
  history:'<path d="M3 5v5h5M3.5 10a9 9 0 1 1 .5 6"/><path d="M12 7v5l3 2"/>',
  settings:'<path d="m9.7 3 .55-1h3.5l.55 1 .46 1.85 2.1 1.21 1.83-.54 1.15.04 1.75 3.04-.6.97-1.4 1.3v2.26l1.4 1.3.6.97-1.75 3.04-1.15.04-1.83-.54-2.1 1.21L14.3 21l-.55 1h-3.5l-.55-1-.46-1.85-2.1-1.21-1.83.54-1.15-.04-1.75-3.04.6-.97 1.4-1.3v-2.26l-1.4-1.3-.6-.97 1.75-3.04 1.15-.04 1.83.54 2.1-1.21z"/><circle cx="12" cy="12" r="3.4"/>',
  help:'<circle cx="12" cy="12" r="9.5"/><path d="M9 9a3 3 0 1 1 4.7 2.45c-1.3.9-1.7 1.1-1.7 2.4M12 17h.01"/>',
  play:'<path d="M6 4.7q0-2 1.8-1l12 7.3q1.5 1 0 2l-12 7.3q-1.8 1-1.8-1z"/>',
  save:'<path d="M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z"/><path d="M7 3v6h9V3M7 21v-7h10v7"/>',
  folder:'<path d="M3 8V6a2 2 0 0 1 2-2h4l2.5 3H19a2 2 0 0 1 2 2v1M3 8v11c0 1 1 1.5 2 1.5h13q1.4 0 1.8-1.5l2-7q.4-1.6-1.2-1.6H8q-1.4 0-2 1.5L3.5 19"/>',
  branch:'<circle cx="6" cy="18" r="2.8"/><circle cx="18" cy="6" r="2.8"/><path d="M6 3v12M18 9q0 9-9 9"/>',
  swap:'<path d="M3 7h17l-4-4M21 17H4l4 4"/>',
  plus:'<path d="M5 12h14M12 5v14"/>', minus:'<path d="M5 12h14"/>',
  x:'<path d="M6 6l12 12M6 18 18 6"/>',
  clock:'<circle cx="12" cy="12" r="9.3"/><path d="M12 6.5V12l3.5 2"/>',
  calendar:'<rect x="3" y="5" width="18" height="16" rx="3"/><path d="M7.5 3v4m9-4v4M3 10h18M8 14h.1m4 0h.1m4 0h.1M8 17h.1m4 0h.1"/>',
  git:'<path fill="currentColor" stroke="none" d="M12 .7a11.5 11.5 0 0 0-3.64 22.4c.58.11.78-.25.78-.56v-2.2c-3.2.7-3.87-1.36-3.87-1.36-.53-1.34-1.28-1.7-1.28-1.7-1.04-.72.08-.71.08-.71 1.16.08 1.77 1.2 1.77 1.2 1.03 1.76 2.69 1.25 3.35.95.1-.75.4-1.25.73-1.54-2.55-.29-5.23-1.27-5.23-5.68 0-1.26.45-2.28 1.18-3.09-.12-.29-.51-1.46.11-3.04 0 0 .96-.31 3.16 1.18a10.95 10.95 0 0 1 5.75 0c2.2-1.49 3.16-1.18 3.16-1.18.62 1.58.23 2.75.11 3.04.73.81 1.18 1.83 1.18 3.09 0 4.42-2.69 5.38-5.25 5.67.41.36.78 1.06.78 2.14v3.23c0 .31.2.67.79.56A11.5 11.5 0 0 0 12 .7Z"/>',
  shield:'<path d="M12 2q4 3 8 3v7q0 6-8 10-8-4-8-10V5q4 0 8-3Z"/><path d="m8.6 12 2.1 2.1 4.6-4.6"/>',
  arrow:'<path d="M4 12h16m-6-6 6 6-6 6"/>',
  check:'<path d="m4 12 5 5 11-11"/>',
  search:'<circle cx="10.6" cy="10.6" r="7"/><path d="m16 16 5 5"/>',
  alert:'<circle cx="12" cy="12" r="9"/><path d="M12 7v6m0 3h.01"/>',
  user:'<circle cx="12" cy="8" r="4"/><path d="M4 21v-2a5 5 0 0 1 5-5h6a5 5 0 0 1 5 5v2"/>',
  code:'<path d="m7 7-5 5 5 5M17 7l5 5-5 5M14 4l-4 16"/>',
  reload:'<path d="M20 5v5h-5m-11 9v-5h5M4 9a8.5 8.5 0 0 1 16 1m0 5A8.5 8.5 0 0 1 4 14"/>',
  trash:'<path d="M3 6h18M9 6V3h6v3M5 6l1 13a2 2 0 0 0 2 2h8a2 2 0 0 0 2-2l1-13M10 10v7m4-7v7"/>',
  commit:'<circle cx="12" cy="12" r="5"/><path d="M2 12h5m10 0h5"/>'
};
function icon(name, size=18) {
  return '<svg aria-hidden="true" width="'+size+'" height="'+size+'" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">'+paths[name]+'</svg>';
}
document.querySelectorAll('[data-icon]').forEach(i => i.outerHTML = icon(i.dataset.icon, i.dataset.icon === 'help'?20:17));
