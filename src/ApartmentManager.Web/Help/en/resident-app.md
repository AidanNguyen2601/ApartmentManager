# Resident app

How residents use the Resident mobile app, so the management office can support them. What residents do in the app appears right away on the matching web screens (invoices, tickets, bookings, visitors...).

## Creating a resident account {#app-account}

1. Open *Residents* and pick the resident (they need a **phone number** and must currently live in an apartment of the project).
2. In the *Resident app account* box, click **Create account**. The user name is the phone number; the **temporary password** is shown only once — send it to the resident privately (SMS / Zalo).
3. Resident forgot their password: click **Reset password** and send the new temporary password.
4. Resident moved out or must be suspended: click **Lock account** (**Unlock** to restore it).

> One account covers every apartment the resident lives in or owns. The *Resident app* column on the *Residents* list shows who already has an account.

## Installing the app and connecting {#app-setup}

- Install the Resident app provided by the management office (Android / iOS).
- On first launch, tap **Server settings** on the sign-in screen and enter the address announced by management, e.g. `https://resident.yourproject.com`. This is needed only once.
- The app says *Cannot reach the server*: check the phone's network and the server address.

## Sign-in, password and language {#app-login}

1. Enter the **phone number** and **temporary password**, tap **Sign in**.
2. On first sign-in the app asks to **change the password** (at least 8 characters, with letters and numbers). *Later* is allowed, but changing it right away is recommended.
3. Residents with several apartments choose one. The app remembers it; switch under **Account › Switch apartment**.
4. **Language:** choose *Tiếng Việt* or *English* on the sign-in screen or under **Account › Language**. The app and error messages follow; content written by management (notices, category names...) stays as entered.
5. **Account › Change password** to change it; **Sign out** when using someone else's phone.

> After 5 wrong passwords in a row the account is locked for 15 minutes. When the session expires the app returns to the sign-in screen.

## Home {#app-home}

- The top card shows the **amount due** (tap it to open invoices and pay with VietQR), or *Nothing to pay*.
- Shortcuts: **Invoices**, **Requests**, **Amenities**, **Notices**, **Visitors**, **Parcels**, **Household & vehicles**. The badge counts pending items (unpaid invoices, open requests, upcoming bookings, unread notices, parcels waiting).
- **Management hotline** (if the project has one): tap to call.
- The bell at the top: personal notifications (new invoice, request updated, booking approved, visitor checked in...). Tap one to mark it read, or **Mark all read**.

## Phone notifications {#app-push}

- Every notification sent to residents (invoice issued, request updated, booking approved / rejected, visitor checked in, parcel arrived, new management notice...) goes to the app's bell **and pops up on the phone**, even when the app is closed.
- On first sign-in the app asks to **allow notifications** — residents choose *Allow*. If they declined, turn it back on under the phone's *Settings › Apps › Resident › Notifications*.
- Tapping a notification opens the *Notifications* screen. While the app is in use, the notification shows as a bar at the bottom; tap **View** to open it.
- Notifications arrive in the **language** selected in the app on that phone (content written by management stays as entered).
- **Signing out** stops notifications on that phone. Locked accounts receive no notifications.

> Push notifications work only after the system administrator has configured Firebase (key file on the server). Until then residents still see everything in the app's bell.

## Invoices and VietQR transfer {#app-invoices}

1. **Invoices** are listed by period with due date and status: *Unpaid*, *Partially paid*, *Paid*, *Cancelled*.
2. Open an invoice to see each fee line, the total, the amount paid and the remaining amount.
3. Invoices with a balance show a **VietQR code**: scan it in a banking app — amount and transfer note are filled in. The **account number** and **transfer note** can be copied. Keep the note unchanged so the accountant can match it quickly.
4. After transferring, tap **I have transferred** and enter the amount (and transaction ID if any). The invoice shows *transfer awaiting confirmation* until the accountant confirms it on the *Payments* screen.
5. The *Payments* section of the invoice lists each payment: *Awaiting confirmation*, *Confirmed* or *Rejected* (with the accountant's reason).

> No VietQR code: the invoice is fully paid, or management has not set up the project's receiving bank account.

## Requests {#app-tickets}

1. Tap **New request**: choose a category, enter a title, details, location (if in a common area), priority *Low / Normal / Urgent*, tap **Send**.
2. Open the request to **Add photo** (take one or choose from the gallery) — possible while the request is open.
3. Track the status: *Submitted › Accepted › In progress › Resolved - awaiting rating › Completed* (or *Rejected*). The handler and the resolution appear in the details.
4. **Conversation**: the resident messages management and sees replies. Management's internal notes are not shown in the app.
5. When management marks it resolved, the resident taps **Rate the resolution** (1–5 stars, comment). **Below 3 stars** the request reopens for management to follow up; 3 stars or more completes it.

## Booking amenities {#app-amenities}

1. **Amenities › Book**: amenities with opening hours, fee per slot (or *Free*) and whether they *need approval*.
2. Pick an amenity, **Change date** (up to the number of days management allows, 14 by default), select **consecutive time slots** (up to the configured maximum). Greyed-out slots are booked or in the past.
3. Enter the number of guests and a note for management, tap **Book**. Any fee is added to the invoice of the period of use.
4. **My bookings**: *Pending approval*, *Confirmed*, *Rejected* (with reason), *Cancelled*. Residents can **Cancel** at least 2 hours before the start time; closer than that, they contact management.

> Each apartment may hold only a limited number of upcoming bookings per amenity (set by management); the app says so when the limit is reached.

## Management notices {#app-notices}

- **Notices** shows notices published for the resident's project / building; pinned ones come first, unread ones in bold.
- Opening a notice marks it *read*. Notices labelled **Needs acknowledgement** have an **I have read and understood** button.
- Management tracks read / acknowledged counts under *Resident notices › Reach*.

## Registering visitors {#app-visits}

1. **Visitors › Register visitor**: name, phone, purpose, number of people, plate number (if parking), visit date (within the next 30 days), note for security.
2. **Multi-day visitor** (housekeeper, contractor): turn it on and choose *Valid until* (up to 90 days).
3. Tap **Register & get code**: the app shows a **6-character code and QR** — send it to the visitor. Security scans or enters it under *Security › Visitors* to let them in; the resident is notified.
4. Statuses: *Expected*, *In the building*, *Left*, *Cancelled*, *Expired*. Tap a visitor to see the code again; **long-press** an *Expected* visitor to cancel the registration.

## Parcels, household and vehicles {#app-household}

- **Parcels**: parcels security received for the apartment (carrier, tracking number, time received). *Waiting at front desk* means it is held at the desk; *Picked up* shows who collected it and when.
- **Household & vehicles**: household members (householder, relationship, who has the app) and registered vehicles (plate, card number). Read-only; to change anything, contact management or send a request in the parking category.

## FAQ {#app-faq}

- **"Your account is not linked to any apartment"**: the resident has not been added as a member of an apartment, or has a move-out date. Check *Apartments › Household members*.
- **"Incorrect username or password"**: make sure the phone number matches the profile; if the password is forgotten use **Reset password**. If the account was locked on the web, **Unlock** it.
- **Transferred but the invoice did not update**: the accountant must confirm it under *Payments › Awaiting confirmation*.
- **New notice not showing**: it must be *Published* (not a draft), not expired, and sent to the resident's building.
- **Phone shows no notification** (but the bell has it): the resident has not allowed notifications for the app in phone settings, battery saver blocks the app, or Firebase is not configured. Sign out and back in to register the phone again.
- **Resident prefers English**: choose *English* on the sign-in screen or under *Account › Language*.
