/* sw.js - offline cache for the PUBLIC QR page only (FRD section 9). It never touches the signed-in portals, and it never
   caches documents: only the page, its assets and the last product details for each scanned QR code. */
var CACHE = 'qrportal-public-v1';
var ASSETS = ['/qr.html', '/css/public.css', '/js/qr-public.js', '/assets/trisquare-logo.jpg'];

self.addEventListener('install', function (e) { e.waitUntil(caches.open(CACHE).then(function (c) { return c.addAll(ASSETS); }).then(function () { return self.skipWaiting(); })); });
self.addEventListener('activate', function (e) {
  e.waitUntil(caches.keys().then(function (ks) { return Promise.all(ks.filter(function (k) { return k !== CACHE; }).map(function (k) { return caches.delete(k); })); }).then(function () { return self.clients.claim(); }));
});

self.addEventListener('fetch', function (e) {
  var req = e.request, url = new URL(req.url);
  if (req.method !== 'GET' || url.origin !== self.location.origin) return;
  var isPage = req.mode === 'navigate' && url.pathname.indexOf('/qr/') === 0;
  var isProduct = url.pathname.indexOf('/api/public/qr/') === 0 && url.pathname.indexOf('/documents') < 0;
  var isAsset = ASSETS.indexOf(url.pathname) >= 0;
  if (!isPage && !isProduct && !isAsset) return;            // everything else goes straight to the network

  e.respondWith(fetch(req).then(function (res) {
    if (res.ok && (isProduct || isAsset)) { var copy = res.clone(); caches.open(CACHE).then(function (c) { c.put(req, copy); }); }
    return res;
  }).catch(function () {
    return caches.match(isPage ? '/qr.html' : req).then(function (hit) { return hit || new Response('', { status: 503 }); });
  }));
});
