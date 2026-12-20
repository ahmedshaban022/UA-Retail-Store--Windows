# StoreFlow Desktop v1.0.3 — release notes

**Release status: `unpublished`.**

StoreFlow is an offline shop programme for keeping a catalogue, tracking stock and purchases, making sales and returns, reviewing reports, and taking backups. It can be used in Arabic or English.

**Version 1.0.3.** This is a security release. It closes two ways of seeing the shop's figures
without the right to see them. It also adds keyboard shortcuts at the till and keeps the sales
register quick on a shop with a long history.

**Every shop should install this release**, above all one where staff share the computer.

## What changed

### Closing the sign-in window now closes the programme

In earlier versions, closing the sign-in window with its **X** button or with Alt+F4 opened the
programme with nobody signed in. The screens that change anything refused to work, but the dashboard
showed the day's sales, the gross profit and the value of the stock to whoever was at the computer.

The programme now ends when the sign-in window is closed, and when the first-run setup is closed.

### Reports are for those whose role allows them

In earlier versions every account could run every report and export it, whatever its role.

- **Owner** and **Manager** run and export reports, as before.
- **Cashier** and **Inventory clerk** no longer can. The **Reports** screen still opens for them,
  and pressing **Run** says that their role does not allow it. That message is in English, in the
  Arabic interface too.
- A cashier can still record the drawer count on that screen.

The **dashboard** is unchanged: every role sees it, including its gross profit and stock value.

### Keyboard shortcuts at the till

| Key | What it does |
|---|---|
| **F2**, **F3**, **F4** | Take the payment as cash, card or other |
| **F9** | Hold the cart |
| **F12** | Confirm the sale |

**Clear cart** has no key, because it does not ask before it empties the cart.

### The sales register shows the newest 500 documents

The register loaded every invoice and return the shop had ever made. It now shows the newest 500,
and says so when there are older ones. Narrow the dates or search to see them. Nothing is deleted.

## Still open

- **The programme does not lock itself** when it is left alone, although the user guide of earlier
  versions said that it did. Use **Sign out** before you leave the computer.
- **There is no limit on wrong passwords**, and no way to change or reset a password from inside the
  programme.
- **Backup files (`.sfb`) are still not encrypted.** They hold the shop's data in the clear. Keep
  them on a protected disk, control who can read them, and use full-disk encryption (for example
  BitLocker) on the disk they are on.
- **An interrupted migration still cannot heal itself.** It needs the copy the programme takes
  before every migration, which is kept under `%APPDATA%\StoreFlow\data\restore-points`.
- **The recovery wizard still has no way out** when the shop's data cannot be read and no backup is
  restored: it offers only **Close**.
- When a price override is not allowed, StoreFlow refuses the sale instead of asking a manager to
  approve it.
- Stock counts are not blind: the person counting can see the recorded quantity, which can
  influence the count.
- The installer is not signed with a publisher's certificate. The SHA-256 proves that the file is
  the one that was published and has not been changed since; it does not prove who published it.

## Installing

The installer is the `StoreFlow-1.0.3-x64.msi` file. On Windows, double-click it and follow the
steps. It installs for the current user and does not need an administrator account. The default
programme location is `%LOCALAPPDATA%\Programs\StoreFlow`.

**Upgrading from an earlier version:** run the new installer. It replaces the programme in place and
leaves `%APPDATA%\StoreFlow` alone, so the shop's catalogue, ledger, accounts and backups carry
over untouched. A shop on v1.0.1 or v1.0.2 can also let the programme do it: open **Settings**, find
**About this programme**, press **Check for updates**, and press **Install now** when it offers
v1.0.3.

**If the installer refuses with "another version of this product is already installed":** that is
Windows Installer saying it will not put the same version over itself. Remove the installed copy
from Windows' *Installed apps* and run the new installer again. The shop's data is not part of the
installation and is left alone.

The shop's data is kept in `%APPDATA%\StoreFlow`, separately from the programme. Installing,
upgrading or removing the programme does not remove that data. Keep your own backups as well.

## Taking the first backup

Once you have completed setup and signed in, open **Backup**, choose the backup target, and press
**Back up now**. The copy goes to the folder or cloud target you selected. The shop's automatic
local backups are kept under `%APPDATA%\StoreFlow\backups`. Keep a copy on a protected disk away
from the shop computer too.

## Check the installer

The installer is published together with a file that holds its SHA-256, and the same hash is
printed on the release's own page, next to the installer. Compare the two before you install: if
they are not the same, the file you were given was changed on the way.

For help, contact the person who supplied or supports your StoreFlow installation.
