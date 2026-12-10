// Errors the page meets, kept for the host's check to read when the page doesn't start.
window.placerErrors = [];
addEventListener('error', e => window.placerErrors.push(e.message + ' (' + String(e.filename || '').split('/').pop() + ':' + e.lineno + ')'));
