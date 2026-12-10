// Browser notifications (board 19): shows each push the club sends and opens its link when tapped.
self.addEventListener('push', event => {
    let data = {};
    try { data = event.data ? event.data.json() : {}; } catch { data = { title: event.data?.text() ?? '' }; }
    event.waitUntil(self.registration.showNotification(data.title || 'Game night', {
        body: data.body || '',
        data: { link: data.link || '/' },
    }));
});

self.addEventListener('notificationclick', event => {
    event.notification.close();
    const link = event.notification.data?.link || '/';
    event.waitUntil(clients.matchAll({ type: 'window', includeUncontrolled: true }).then(list => {
        const open = list.find(c => c.url === link);
        return open ? open.focus() : clients.openWindow(link);
    }));
});
