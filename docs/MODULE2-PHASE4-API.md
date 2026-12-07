# Module 2, Phase 4: API

| Endpoint | Policy | Purpose |
|---|---|---|
| `POST api/sales-orders/{id}/qr-codes` | AdminOnly | Manual generate/top-up for an order (existing) |
| `GET api/qr-codes`, `GET api/qr-codes/{id}` | PortalData | List/detail; `origin` filter (SalesOrder / SalesOrderLess); SO-less shows as-built "Not applicable" |
| `GET api/qr-codes/{id}/history` | ReadAll | Lifecycle and generation history of one panel |
| `POST api/qr-codes/sales-order-less` | QrSalesOrderLess | Sales-order-less QR (reason mandatory, `clientRequestId` makes retries safe) |
| `GET api/qr-generation/runs`, `GET .../{id}` | ReadAll | Run log incl. Blocked and Failed runs |
| `POST api/qr-generation/runs/{id}/retry` | AdminOnly | Retry a Failed/Blocked sales-order run |
| `GET api/special-approvals` | ReadAll | List |
| `POST api/special-approvals` | AdminOnly | Record approval, then generate that FG immediately; the result carries the generation outcome |
| `POST api/special-approvals/{id}/revoke` | AdminOnly | Withdraw; existing QR codes stay |

* Policy `QrSalesOrderLess` = roles in `Qr:SalesOrderLessRoles` (internal roles only, never Auditor); empty means Administrator.
* `IQrAutoGeneration` (`OnAsBuiltLockedAsync`, `OnSpecialApprovalAsync`) never throws: the caller's own change stands and the outcome is returned as data.
  **The as-built lock flow must call `OnAsBuiltLockedAsync` once it exists (Q5).**
* `DataScope.Panels()` now includes SO-less panels: staff see all, a primary customer sees its own.
* Known gap: order-joined reports (document status, dashboards) still exclude SO-less panels.
