# Connectivity Manager

Multi-server RDP + URL launcher for Windows (.NET 8 WinForms): embedded Remote Desktop sessions and web pages in tabs, a site / group tree, tile overview, in-app server editing and a Credential Manager. Light and dark themes.

> Vibe-coded with [Claude Code](https://claude.com/claude-code), Anthropic's AI coding assistant.

## Screenshots
*(Demo data - all sites, servers and addresses are fictional.)*

**Site overview** - tree of groups and sites, one card per server or web page, connect / copy buttons on every card.

![Site overview, light theme](docs/screenshots/main-light.png)

**Dark theme**

![Site overview, dark theme](docs/screenshots/main-dark.png)

**Add a server** to an existing or new group / site, and pick a saved credential.

![Add server dialog](docs/screenshots/add-server.png)

**Credential Manager** - save a sign-in once and reuse it across servers.

![Credential Manager](docs/screenshots/credential-manager.png)

**Assign a credential** to many servers at once.

![Assign credential to servers](docs/screenshots/assign-credential.png)

## Download
Get `ConnectivityManager-Setup.exe` from the [latest release](https://github.com/spdeveloper1993/ConnectivityManager/releases/latest).

## License
MIT - see [LICENSE](LICENSE).

## Installation requirements
For installing `ConnectivityManager-Setup.exe` on a new computer.

### Required
| Item | Details |
|---|---|
| Windows | Windows 10 or 11, 64-bit (Home, Pro or Enterprise). 32-bit and ARM PCs are not supported. |
| Installer | `ConnectivityManager-Setup.exe` (about 53 MB), copied to the PC. |
| Disk space | About 200 MB. |
| Network | The PC must reach each server on its RDP port (3389, or the port given in the list), over VPN if your network needs it. |

### Already included, nothing to install first
- **.NET runtime** - bundled inside the app.
- **Microsoft Edge WebView2 runtime** (in-app web pages) - Windows 11 has it; on Windows 10 the installer adds it only if missing.
- **Remote Desktop client** - built into every Windows edition.
- **Admin rights** - not needed; installs for the current user by default. Choosing "all users" in the wizard needs admin.
- **Excel** - not needed to import. Only needed (or any spreadsheet app) to edit the server list file.

### Notes for a new PC
1. **Server list does not carry over.** It is stored encrypted for one Windows user (`%AppData%\ConnectivityManager\servers.dat`) and cannot be read by another PC or user. Import it again with File > Import from Excel... If you have no file, File > Generate sample Excel file... gives a template.
2. **Unsigned installer.** Windows SmartScreen may show "unknown publisher": choose More info > Run anyway. On PCs with Smart App Control turned on, Windows may block the installer entirely; a code-signing certificate, or turning Smart App Control off on that PC, avoids this.
3. **Company-managed PCs.** IT policies (AppLocker, application allow-lists) may block it. Ask IT to allow `ConnectivityManager.exe`.
4. **External links.** URLs opened in a separate window use Edge or Chrome if installed, otherwise the default browser.

## Build / run (on Windows, .NET 8 SDK installed)
    dotnet run
    dotnet publish -c Release -r win-x64 --self-contained false   # -> bin\Release\net8.0-windows\win-x64\publish

## First use
File > Import from Excel... and pick PACS.xlsx. No file yet? File > Generate sample Excel file... saves a template with example rows and an Instructions sheet.
Entries are stored encrypted (Windows DPAPI, current user) in %AppData%\ConnectivityManager\servers.dat.
Delete or lock down the Excel file afterwards - it holds plain-text passwords.

## Usage
- Tree: Sites > Group > Site > servers. Type in the filter box to search.
- Click a site: tile view (EIS / Host / PACS / Service Access / Vue Motion ...).
- Double-click a tile or tree server: opens the RDP session inside the app with that server's username/password.
- URL entries (e.g. ILO): double-click opens the page in a browser tab inside the app (Edge WebView2 runtime required; preinstalled on Windows 11 and most Windows 10).
- Session > Connect / Disconnect all in site. Right-click the tree for the same.
- Tools > Open with mstsc (external) is a fallback using a temporary Windows credential.
- Tab strip above the right pane: the site overview tab plus one tab per open session (x or middle-click closes it).
- Add a server inside the app: toolbar "Add server", Edit > Add server... (Ctrl+N), or right-click a group / site > "Add server here...". Pick an existing group and site from the lists, or type a new name to create one. Edit (F2) and Duplicate work the same way; right-click a tile > Edit... too.
- Credential Manager (toolbar "Credentials", Tools > Credential Manager..., Ctrl+K): save named sign-ins (username + password) once and reuse them. Assign one when adding or editing a server, with right-click > Assign credential (on a server, or on a whole site / group), or with "Assign to servers..." in the Credential Manager. Changing a credential updates every server that uses it. Deleting one copies its sign-in into the servers that used it, so they keep working.
- Credentials are stored encrypted for your Windows user in %AppData%\ConnectivityManager\credentials.dat; File > Reset stored data deletes them too.
- Toolbar under the menu: Import, New, Edit, Delete, Connect, Full screen, Disconnect, copy IP / user / password, and a light/dark toggle (right). Ctrl+F jumps to the sidebar search; Esc clears it.
- Full screen: F11, View > Full screen, the Full screen button on the session bar, or "Connect full screen" in the right-click menus. Use "Exit full screen" (session bar) or F11 to leave.
- Copy IP / username / password: buttons on each tile, in the session bar, and in the right-click menu (password clears from the clipboard after 30 s). Connecting to an RDP server also copies its password automatically. Paste with Ctrl+V into the Windows credential prompt.
- Connected tiles show a preview of the session, refreshed while that session is on screen.

## Making an installer
Double-click `build-installer.bat` (needs the .NET 8 SDK and internet, once).
It publishes a self-contained single-file build (the app's code is inside the .exe, so Smart App Control has no unsigned DLL to block), bundles the WebView2 runtime installer, installs Inno Setup via winget if needed,
and produces `installer\Output\ConnectivityManager-Setup.exe`. Without Inno Setup it makes `installer\ConnectivityManager-portable.zip` instead.
Share the Setup.exe - see Installation requirements above. Uninstall asks whether to delete the saved server list.
