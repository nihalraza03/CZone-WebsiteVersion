# Legacy reference review

> The legacy project folder was removed on 31 December 2026. This review is kept as a record; the paths and commands below no longer work here.

Reviewed statically on 31 October 2026. Original extraction: `CZone 2nd cleaned for gpt upload [LEGACY PROJECT]`. New code lives only under `src/`. No archive file is present in the supplied workspace, so the handoff's RAR hash cannot be rechecked. The extracted material is retained in place and excluded from future Git publication because it contains old binaries/configuration.

`Computer.dll` is 19,456 bytes; SHA-256 `d0564a4f35623926c67a26d42935e1d9826ec83e1cb9a35fe4ed557382e92d18`, matching the handoff. Repository-local ILSpy CLI 9.1.0.7988 decoded 74 managed method bodies; the Computer helper class was also decompiled to C# and read. The tool reads metadata/IL; no legacy method or bundled executable was run. Decompiled code is not the original library source.

Reproduce from the repository root after `dotnet tool restore`:

```powershell
dotnet tool run ilspycmd --ilcode -o .local/legacy-review "CZone 2nd cleaned for gpt upload [LEGACY PROJECT]/CZone 2nd cleaned for gpt upload/CZone 2nd attempt/Computer.dll"
dotnet tool run ilspycmd -t Computer.Computer -o .local/legacy-review "CZone 2nd cleaned for gpt upload [LEGACY PROJECT]/CZone 2nd cleaned for gpt upload/CZone 2nd attempt/Computer.dll"
```

| Evidence inspected | Verified finding and replacement |
| --- | --- |
| Legacy sln/csproj | One .NET Framework 4.7.2 WinForms app; Computer.dll, Guna UI2 2.0.4.6 and ReportViewer dependencies. Rebuild UI in Razor, reuse workflow knowledge only. |
| GetConnection, IL lines 271–318 | Hardcoded `.\SQLEXPRESS` / CSMS integrated-security connection; synchronous Open; catches failure with MessageBox and returns connection. Use owning service configuration and async/disposed persistence. |
| IsValidNamePass, IL lines 321–422 | Username/password concatenated into SQL. Replace with Identity supported hashing and parameterized account queries. |
| ForgotPassword; AddUser/ChangeUser; User accessors; recovery form | Password passed directly, retrieved and displayed in MessageBox. Replace with expiring single-use reset flow. No legacy password becomes a usable migrated credential. |
| AddBrand/Category/Product and updates | Several CRUD paths parameterize values. It would be inaccurate to call every legacy query injectable. |
| DisplayAndSearch and PAL search handlers | Raw query strings and UI control coupling; name searches concatenate text. Replace with DTO filters and parameterized API queries. |
| SaveOrder, IL lines 1829–1995 | One nine-field summary INSERT; no item-row or stock-write operations in the method. Live DB triggers are unknown. Implement snapshots and Inventory-owned reservation protocol. |
| ChangeOrder, IL lines 1998–2173 | Binds @GrandTotal without updating Grand_Total. New confirmed records are immutable; calculate centrally. |
| Count, IL lines 2247–2302 | Success returns before connection.Close. Use scoped/disposed contexts/connections. |
| PAL/UserControlOrders.cs, paid/discount handlers | Due is paid minus total, with discount handled separately. New due is grandTotal minus paid; reject overpayment atomically. |
| SQLQuery1.sql | Partial schema, Order_Id/Orders_Id mismatch, unique customer number, destructive DELETE. Never executed. Use complete new migrations with repeat customer purchases. |
| DataSet.xsd, DataSet.Designer.cs, FormReport, Report.rdlc | Reporting SQL outside DLL: Orders SELECT/INSERT/UPDATE/DELETE commands plus GetOrdersReport TableAdapter. New reports must call APIs and enforce ownership/masking. |

Legacy file hashes were captured in ignored `.local/legacy-before.json` for a before/after preservation check. All 203 hashes were verified unchanged after milestone 3. Decompilation artifacts stay ignored under `.local/legacy-review`. Neither the old application nor its database was executed/inspected. The owner confirmed the original database is missing. New service-owned migrations and explicitly synthetic seeds now supply the replacement; no historical customer/order data or trigger behavior is claimed recovered. Original library source, complete schema/backup, triggers and live data mapping remain unavailable. Any later import requires a supplied backup and separate dry-run mapping.
