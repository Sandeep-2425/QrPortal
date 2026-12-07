/* nav.js - the menu of each of the four portals (FRD section 1) and the pages a portal may open.
   shell.js builds the sidebar from this and sends a user who opens another portal's page back to their own dashboard.
   This is display and routing only; every API endpoint enforces access again on the server. */
(function () {
  'use strict';
  var R = ['Administrator'];                       // item roles: omitted = every user of the portal
  window.QRNav = {
    // pages every signed-in portal user may open (detail pages are scoped by the API)
    shared: ['/account.html', '/qr-detail.html', '/order-detail.html'],
    Administrator: {
      home: '/dashboard.html',
      items: [
        { path: '/dashboard.html', label: 'Dashboard', icon: 'dashboard' },
        { path: '/admin/accounts.html', label: 'Accounts & Registrations', icon: 'userplus', roles: R },
        { path: '/admin/primary-customers.html', label: 'Primary Customers', icon: 'users', roles: R },
        { path: '/admin/secondary-customers.html', label: 'Secondary Customers', icon: 'users', roles: R },
        { path: '/admin/sales-orders.html', label: 'Sales Orders', icon: 'orders', roles: R },
        { path: '/admin/dispatch-advices.html', label: 'Dispatch Advices', icon: 'truck', roles: R },
        { path: '/admin/deliveries.html', label: 'Deliveries', icon: 'box', roles: R },
        { path: '/admin/qr-codes.html', label: 'QR Code Management', icon: 'qr', roles: R },
        { path: '/admin/documents.html', label: 'Document Management', icon: 'doc', roles: R },
        { path: '/admin/audit.html', label: 'Audit Trail', icon: 'history', roles: R },
        { path: '/admin/settings.html', label: 'System Settings', icon: 'settings', roles: R },
        { path: '/users.html', label: 'Users', icon: 'users', roles: R },
        { path: '/account.html', label: 'Profile', icon: 'account' }
      ]
    },
    PrimaryCustomer: {
      home: '/primary/dashboard.html',
      items: [
        { path: '/primary/dashboard.html', label: 'Dashboard', icon: 'dashboard' },
        { path: '/primary/sales-orders.html', label: 'Sales Orders', icon: 'orders' },
        { path: '/primary/dispatch-advices.html', label: 'Dispatch Advices', icon: 'truck' },
        { path: '/primary/deliveries.html', label: 'Deliveries', icon: 'box' },
        { path: '/primary/products.html', label: 'Products / Panels', icon: 'box' },
        { path: '/primary/qr-codes.html', label: 'QR Codes', icon: 'qr' },
        { path: '/primary/documents.html', label: 'Document Management', icon: 'doc' },
        { path: '/primary/secondary-customers.html', label: 'Secondary Customers', icon: 'users' },
        { path: '/primary/activity.html', label: 'Activity History', icon: 'history' },
        { path: '/account.html', label: 'Profile', icon: 'account' }
      ]
    },
    SecondaryCustomer: {
      home: '/secondary/dashboard.html',
      items: [
        { path: '/secondary/dashboard.html', label: 'Dashboard', icon: 'dashboard' },
        { path: '/secondary/orders.html', label: 'Purchase Orders', icon: 'orders' },
        { path: '/secondary/dispatch.html', label: 'Dispatch Information', icon: 'truck' },
        { path: '/secondary/products.html', label: 'Products / Panels', icon: 'box' },
        { path: '/secondary/qr-codes.html', label: 'My QR Codes', icon: 'qr' },
        { path: '/secondary/documents.html', label: 'Documents', icon: 'doc' },
        { path: '/account.html', label: 'Profile', icon: 'account' }
      ]
    },
    Auditor: {
      home: '/auditor/dashboard.html',
      items: [
        { path: '/auditor/dashboard.html', label: 'Dashboard', icon: 'dashboard' },
        { path: '/auditor/sales-orders.html', label: 'Sales Orders', icon: 'orders' },
        { path: '/auditor/dispatch-advices.html', label: 'Dispatch Advices', icon: 'truck' },
        { path: '/auditor/products.html', label: 'Products / Panels', icon: 'box' },
        { path: '/auditor/qr-codes.html', label: 'QR Code Registry', icon: 'qr' },
        { path: '/auditor/document-status.html', label: 'Document Status', icon: 'doc' },
        { path: '/auditor/audit.html', label: 'Audit Trail', icon: 'history' },
        { path: '/account.html', label: 'Profile', icon: 'account' }
      ]
    }
  };
})();
