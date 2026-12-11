// Browser notifications (board 19): this browser's push subscription, for the Notifications page.
function key(base64url) {
    const s = (base64url + '='.repeat((4 - base64url.length % 4) % 4)).replace(/-/g, '+').replace(/_/g, '/');
    return Uint8Array.from(atob(s), c => c.charCodeAt(0));
}

function plain(sub) {
    const j = sub.toJSON();
    return { endpoint: j.endpoint, p256dh: j.keys.p256dh, auth: j.keys.auth };
}

// { supported, permission, endpoint }: whether this browser can take notifications and is subscribed now.
export async function state() {
    if (!('serviceWorker' in navigator) || !('PushManager' in window) || !('Notification' in window)) {
        return { supported: false, permission: 'denied', endpoint: null };
    }
    const reg = await navigator.serviceWorker.getRegistration('/');
    const sub = reg ? await reg.pushManager.getSubscription() : null;
    return { supported: true, permission: Notification.permission, endpoint: sub ? sub.endpoint : null };
}

// Asks the browser for permission and subscribes with the club's key; { endpoint, p256dh, auth } or { error }.
export async function subscribe(publicKey) {
    try {
        const permission = await Notification.requestPermission();
        if (permission !== 'granted') {
            return { error: 'Your browser said no. Allow notifications for this site in its settings, then try again.' };
        }
        const reg = await navigator.serviceWorker.register('/push-sw.js', { scope: '/' });
        await navigator.serviceWorker.ready;
        const existing = await reg.pushManager.getSubscription();
        const sub = existing ?? await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: key(publicKey) });
        return plain(sub);
    } catch (e) {
        return { error: 'This browser could not turn notifications on: ' + (e && e.message ? e.message : e) };
    }
}

// Unsubscribes this browser; returns the endpoint it had, or null.
export async function unsubscribe() {
    const reg = await navigator.serviceWorker.getRegistration('/');
    const sub = reg ? await reg.pushManager.getSubscription() : null;
    if (!sub) {
        return null;
    }
    const endpoint = sub.endpoint;
    await sub.unsubscribe();
    return endpoint;
}
