# Screen guide

## Dashboard {#home}

Widget-based home page. **Customize page** to add / remove / drag / resize widgets; **Default** restores the role-based layout. "To-do" only counts work in the modules (and buildings) you handle; click an item to open the matching list.

## Apartments {#apartments}

Project apartments: billable area, type, occupancy, handover date. Filter by building and status; search by code. **Add apartment** (Manage projects permission). Generate apartments in bulk under *Projects & buildings*.

## Apartment details {#apartments-detail}

Household members, vehicles and invoices of the apartment. **Add household member** (new person or an existing resident), set the householder, move-in / move-out dates and residence registration. Removing members needs its own permission; for residents who moved out, enter a move-out date instead of deleting.

## Residents {#residents}

Project resident records (ID numbers are masked unless you can manage residents). Search by name, phone, apartment code. The *Resident app* column shows whether an account exists.

## Resident profile {#residents-detail}

Personal details, current apartments, app account. **Create account** (username = phone number, temporary password shown once), **Reset password**, **Lock / Unlock** the account.

## Vehicles {#vehicles}

Registered vehicles: type, plate, card number, status. *Active* vehicles are charged monthly parking from the fee schedule. Plates and card numbers must be unique among active vehicles.

## Billing periods {#billing}

Per period (month): apartments with water readings, invoices, billed, collected, rate. Follow the process: **Generate invoices** (Accountant) → review → **Issue** (Head of Management) → collect → **Close period**. Accounts limited to some buildings cannot generate / issue (whole-project actions).

## Meter readings {#billing-meters}

Choose the period, meter type and building; enter new readings — previous readings come from the last period. Highlighted rows have a new reading below the old one — tick *Meter replaced* if correct. Issued periods cannot be edited.

## Invoices {#billing-invoices}

All invoices; filter by period, status, building, *Overdue only*. *Draft* = not issued yet; *Transfer awaiting confirmation* = the resident reported a transfer. Click a row for details.

## Invoice details {#billing-invoices-detail}

Charges, VietQR code, payment history. **Record payment** (cash / transfer seen on the statement), **Add charge / deduction** (while not fully paid), **Cancel invoice** (only without payments; needs the issue permission).

## Payments {#billing-payments}

Transfers reported by residents and recorded payments. *Awaiting confirmation* tab: match the bank statement by transfer note, then **Confirm** or **Reject** (with a reason for the resident).

## Receivables {#billing-debts}

Apartments with issued, unpaid invoices: invoice count, amount outstanding, earliest due date, days overdue. Click a row to open the apartment. Aging details in the *Receivables by age* report.

## Fee schedule {#billing-schedule}

Management fee rate (VND/m²/month), tiered water prices, electricity price (0 if residents contract directly), parking fees per vehicle type, due day, transfer note prefix, note printed on invoices. Changes apply to periods generated afterwards.

## Tickets & requests {#tickets}

Tabs *Open, New, Overdue, Assigned to me, All*; filter by category. **Log a ticket** from the hotline / desk. The due time follows the priority; overdue rows are red.

## Ticket details {#tickets-detail}

Assign a handler and priority; change status (**Start work**, **Mark resolved**, **Reject**, **Close**); talk with the resident or write internal notes; on-site photos. History is recorded automatically.

## Amenities & bookings {#amenities}

*Bookings* tab: approve / reject / cancel, **Book for resident**. *Amenity list* tab: opening hours, slot length, fee per slot, deposit, approval required, max days ahead, rules.

## Resident notices {#notices}

Draft, edit, **Publish** (publish permission), **Archive**. See the **Reach** of published notices. Notices target the whole project or specific buildings, can be pinned and can require acknowledgement.

## Visitors {#security-visits}

*Check visitor code*: enter the 6-character code from the resident → **Let in** / **Check-out**. **Walk-in visitor** for visitors without registration. Filter the list by date and status.

## Parcels {#security-parcels}

**Receive parcel**: choose the apartment, recipient on the label, carrier, tracking number, shelf → the resident is notified in the app. **Hand over** on pickup, **Return** when sent back to the courier.

## Equipment {#operations}

Equipment records (group, location, warranty, contractor, status). Wrench icon: **log** maintenance / repair; calendar icon: the equipment's plans. Recent maintenance log below.

## Maintenance schedule {#operations-plans}

Recurring plans: task, interval, next due date, checklist. **Done** logs the work and moves the due date by the interval. Filter *Overdue / within 7 days only*.

## Reports {#reports}

Standard and custom reports you can view, grouped by topic. The search box filters by name.

## View a report {#reports-view}

Choose a date / period range and click **View report**. Chart (hover for values) and data table (choose columns, drag, paging like every grid). **Export CSV (Excel)** needs the export permission.

## Report designer {#reports-designer}

Report designers only. Write **one SELECT query** over the `report.*` views (columns listed on the right); name columns with `AS "Column name"`; use the parameters `@tu_ngay`, `@den_ngay`, `@tu_ky`, `@den_ky`. Queries run under a **read-only** account, filtered to the viewer's project / buildings, up to 15 seconds and 5,000 rows. **Test run** before **Save**.

## Projects & buildings {#projects}

Project details, the **receiving bank account** (VietQR on invoices — check it carefully before issuing), buildings. Grid icon: **Generate apartments** by floor range and apartments per floor.

## Catalogs {#catalog}

Shared catalogs: departments, positions, partners and business lists (ticket categories, notice categories, equipment groups, visit purposes, relationships). Items in use cannot be deleted — mark them inactive.

## Management staff {#admin-users}

Staff accounts: roles, projects, **Individual permissions** (grant / deny), **Data scope** (building limits). Changing permissions / buildings signs the user out. **Reset password** with the lock icon.

## Roles & permissions {#admin-roles}

*Role list* tab: add / edit roles. *Permission matrix* tab: tick to grant a permission to a role, saved immediately. The System administrator role always has every permission.

## Activity log {#admin-audit}

Who signed in (including failed attempts), added, changed or deleted what, and when. Filter by action, data type, user, date range; click a row for old / new values.

## My profile {#profile}

Your details, current permissions, change password.

## Notifications {#notifications}

Notifications sent to you (assigned tickets, payments to confirm, maintenance due…). Click to open; **Mark all as read**.
