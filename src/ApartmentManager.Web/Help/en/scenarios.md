# Business scenarios

Each scenario describes an end-to-end process: who does what, on which screen, and the expected result. Use them to train new staff and to try the system with the sample data (demo accounts at the bottom).

## 1. Monthly fee collection {#sc-billing}

**Who:** Technician (meter readings) · Accountant (invoices, confirming money) · Head of Management (issuing, closing) · Resident (pays in the app).

1. **Technician** opens *Fees & invoices › Meter readings*, chooses the period and building and enters each apartment's new water reading (previous readings come from the last period). Tick *Meter replaced* where applicable. Click **Save readings**.
2. **Accountant** opens *Billing periods* and clicks **Generate invoices** for the period. The system computes: management fee (area × rate), tiered water, electricity (if collected), parking for active vehicles, and amenity fees used. A warning appears if some apartments have no reading.
3. **Accountant** reviews in *Invoices* and adds extra charges or deductions on each draft invoice (*Add charge / deduction*). For larger changes, fix the readings and click **Regenerate**.
4. **Head of Management** clicks **Issue** in *Billing periods*. Residents are notified and see the invoice with a VietQR code in the app. Issued periods cannot be regenerated.
5. Residents pay (see scenario 2). Cash at the desk: the accountant opens the invoice and clicks **Record payment**.
6. **Accountant** follows up in *Receivables*; the system sends weekly overdue reminders.
7. At period end the **Head of Management** clicks **Close period**. Unpaid invoices stay in Receivables.

**Check:** the *Fee revenue by period* report shows the new period; *Receivables by age* lists the unpaid apartments.

## 2. Resident pays by VietQR {#sc-payment}

1. The resident opens the invoice in the app and scans the **VietQR code** with a banking app: amount and transfer note are pre-filled.
2. After transferring, the resident taps **I have transferred**.
3. **Accountant** opens *Payments* (*Awaiting confirmation*), matches the bank statement by transfer note and clicks **Confirm** (with the transaction ref if available). The invoice updates and the resident is notified.
4. If the money is not on the statement, click **Reject** with a reason (visible to the resident).

## 3. Ticket from report to closure {#sc-ticket}

1. The resident sends a ticket in the app (with photos), or **Customer service** logs it from the hotline / desk via *Tickets & requests › Log a ticket*.
2. **Customer service / Head of Management** opens it and sets the **assignee** and **priority**. The SLA is computed: urgent 4 hours, high 24 hours, normal 3 days, low 7 days.
3. **Technician** is notified, clicks **Start work**, talks with the resident (or writes internal notes the resident cannot see), and clicks **Mark resolved** with a resolution.
4. The resident **rates** it in the app. Below 3★ the ticket **reopens** automatically; 3★ or more closes it.
5. Overdue tickets trigger reminders. Monitor with the *Resolution performance by staff* and *Overdue tickets* reports.

## 4. Welcoming a new resident {#sc-move-in}

1. **Customer service** opens *Apartments*, picks the apartment and clicks **Add household member**: a new person or an existing resident record; set relationship, householder, move-in date and residence registration.
2. On the resident page click **Create account**: the username is the phone number and the temporary password is shown once — send it privately (SMS/Zalo).
3. Register vehicles in the apartment's *Vehicles* tab: plate, card number. Parking fees go onto the monthly invoice automatically.
4. When a resident moves out, edit the member and enter a **move-out date** (keep the history rather than deleting); lock the app account if needed.

## 5. Amenity booking {#sc-amenity}

1. The resident picks an amenity, date and time slot in the app. Double booking is **blocked at the database level**.
2. For amenities that need approval, **Customer service** goes to *Amenities & bookings › Bookings* and clicks **Approve** or **Reject** (with a reason). The resident is notified.
3. Staff can **Book for resident** when the resident calls.
4. Fees of approved bookings go onto the invoice of the period used.

## 6. Visitors and parcels {#sc-security}

1. The resident registers a visitor in the app and receives a **6-character code / QR** to send to the visitor.
2. **Security guard** opens *Security › Visitors*, enters the code in *Check visitor code* and clicks **Let in**; the resident is notified. On leaving: **Check-out**.
3. Visitors without registration: click **Walk-in visitor** and enter the details and apartment.
4. Parcels: *Security › Parcels › Receive parcel*, choose the apartment, carrier and shelf → the resident is notified. On pickup click **Hand over** with the recipient's name; if uncollected, **Return**.

## 7. Resident notices {#sc-notice}

1. **Customer service** drafts a notice in *Resident notices*: category, target buildings (empty = whole project), pinned, acknowledgement required, expiry date. Save as draft.
2. **Head of Management** reviews it and clicks **Publish**; the notice appears under *Notices*, in the app's notification bell and is **pushed to residents' phones** (once Firebase is configured — see *Resident app › Phone notifications*).
3. Track **Reach** (accounts that read / acknowledged) and the *Notice reach* report.

## 8. Equipment maintenance {#sc-maintenance}

1. **Technician** records equipment in *Operations › Equipment* (group, location, warranty, maintenance contractor).
2. Create **maintenance plans** (task, interval, checklist) in *Maintenance schedule*. Reminders are sent before the due date.
3. When done click **Done** and log it (work, performed by, cost, result); the next due date moves by the interval.
4. Unexpected breakdowns: log a *Repair* entry and update the equipment status.
5. Track costs with the *Maintenance cost by equipment group / by month* reports.

## 9. Setting up a new staff member {#sc-permissions}

1. **Administrator** opens *Setup › Management staff › Add staff*: details, **roles** (permission groups), assigned **projects**. The initial password is shown once.
2. Needs slightly different rights: **Individual permissions** tab → *Grant* or *Deny* individual permissions (the *Effective* column shows the result).
3. Limit to some buildings: **Data scope** tab → choose buildings. No building selected = all buildings of the project.
4. See the big picture in *Roles & permissions › Permission matrix*; tick a cell to grant / remove a permission for a whole role.
5. Every sign-in, addition, change and deletion is recorded in the *Activity log*.

## 10. Reports and custom reports {#sc-reports}

1. Open *Reports*, choose a report, adjust **From / To date** or **From / To period**, click **View report**. Hover the chart to see values; click **Export CSV (Excel)** if you have the export permission.
2. **Administrators** create their own reports in *Report designer*: write a SELECT query over the `report.*` views (list on the right), **Test run**, choose a chart and who can view it, **Save**.
3. Pin a report to the home page: *Dashboard › Customize page › Add widget*.

## Demo accounts {#sc-demo}

Password `Demo@2026`: `truongbql` (Head of Management), `ketoan` (Accountant), `thungan` (cashier — denied invoice generation), `cskh`, `kythuat`, `baove`, `baove2` (building B only), `truongca` (granted resident viewing). Resident in the app: `0901234567` (see the *Resident app* part at the end of this help for how to use the app).
