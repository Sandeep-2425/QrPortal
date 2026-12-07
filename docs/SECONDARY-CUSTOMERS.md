# Secondary Customers: registration, approval and order visibility

Hierarchy: **TriSquare → Primary Customer → Secondary Customer**.

## How the hierarchy is mapped (and why)

The SAP Business One data was inspected before choosing a mapping:

| SAP field | Content in the source | Usable? |
|---|---|---|
| `OCRD.FatherCard`, `ORDR.FatherCard` | empty on every row | no |
| `ORDR.U_Contractor` | empty | no |
| `ORDR.ShipToCode` | ship-to address name, often the Primary's end customer (e.g. `SUZUKI SPORTS DIRECT`, 234 orders of C0000001) but also the Primary's own name variants (`GRAYS OF CAMBRIDGE INT LTD`) | as a hint only |

So SAP is **not** taken as the source of truth for "which order belongs to which secondary customer". The portal keeps
that relationship itself, set by the Primary Customer or an Administrator:

* `app.SecondaryCustomerOrderAccess` (existing): one order mapped to one secondary customer.
* `app.SecondaryCustomerShipTo` (new): one SAP ship-to name of a primary customer linked to one of its secondary customers.
  Every order of that primary with that ship-to, including future ones, belongs to the secondary customer.
  Key `(PrimaryCustomerId, ShipToCode)`: a ship-to can belong to only one secondary customer.

`sap.SalesOrder.ShipToCode` (new column) is filled by the Sales Order import. The SAP source is still read-only.

## Visibility (enforced in `IDataScope`, not only in the menu)

| Caller | Sales orders |
|---|---|
| Administrator / Auditor | all (unchanged) |
| Primary Customer | own customer's orders (unchanged). **Sales Orders** shows all of them, including orders shipped to its secondary customers (the separate *My Customers' Sales Orders* page was removed on 2026-12-05). The API still accepts `view=own` (orders not attributed to any of its secondary customers) and `view=customers`, optionally with `secondaryCustomerId` of one of its own secondaries (another tenant's id is a 404); no page uses them now. |
| Secondary Customer | **Purchase Orders**: mapped orders ∪ orders whose ship-to is linked to it. `view` / `secondaryCustomerId` are ignored. |

Order lines, panels, QR codes, dispatches, deliveries and documents all derive from the same order scope.
An id outside the caller's scope is always a 404.

## Self-registration and approval

* Sign-in page, Secondary Customer tab: **New Secondary Customer? Register Here** → `/register.html?portal=secondary`.
* `POST /api/registrations/secondary-customer` (anonymous, rate limit `register`): company, contact, email, mobile, login ID,
  password + confirmation, and the primary customer chosen from `GET /api/registrations/primary-customers?q=` (3+ letters,
  10 names, portal-enabled primary customers only). Duplicates refused: login ID, email, mobile (same rules as other
  registrations), and the same company name under the same primary customer (an existing secondary or a pending request).
* The account is `PendingApproval` and cannot sign in.
* Reviewers: the **primary customer it named** (`/api/secondary-registrations`, Secondary Customers page and dashboard) and
  **any administrator** (`/api/registrations`, Accounts & Registrations). The first decision counts: once approved or rejected,
  neither reviewer can change it (a rejected secondary customer can register again).
* Approval creates the secondary customer under that primary in one transaction, optionally with ship-to links and QR download
  permission. History (submitted, sign-in refusals, approved / rejected, by whom and in which role, note or reason) comes from
  the audit log: `GET .../{id}/history`.

## Rolling out to a database

1. Apply migration `20261204075356_SecondaryRegistrationAndShipTo` (adds the column, the table, and relaxes `CK_User_TypeScope`
   so a pending secondary registration may have no secondary customer yet).
2. Run a full import once to fill `ShipToCode` on existing orders: `QRPortal.Api sync-sales-orders --full`
   (every order is reported as "updated" this one time).
