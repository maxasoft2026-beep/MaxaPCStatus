# MaxaPCStatus

**English** · [Български](#български)

Free, open-source Windows program that shows the health and load of your computer on one screen, says in plain words what is wrong and lets you stop programs that slow it down.

- **Licence:** MIT · **Publisher:** MaxaSoft · signed with a Certum Open Source Code Signing certificate
- **Website:** https://maxasoft.app/en/windows/maxapcstatus/
- **Requires:** Windows 10 / 11 (64-bit), [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64), Microsoft Edge WebView2

## Features

- **One screen** – processor, memory, graphics card, drives, RAID and network. What cannot be checked is grey, never “everything is fine”.
- **Watches quietly** – while only the icon next to the clock is visible, it checks the disks, the Windows mirror, the free space and the temperatures once a minute and shows a Windows notification when something is really wrong. It can be turned off.
- **Every drive on its own** – small satellites around the “Drives” portal and a page with a separate portal for each drive: health, life left (SSD), hours in use and bad sectors, read from the drive’s own report. It warns when an SSD has 10% of its life left or less.
- **Every graphics card on its own** – its load and the programs that use it. If the computer has a built-in and a separate card, you choose which one each program runs on; it is the same choice as in Windows “Settings” → “Display” → “Graphics”. You can undo it at any time, and removing the program undoes it too.
- **Network drives, NAS and cloud drives** – space and connection for mapped drives and for folders you add. Synology, QNAP and ASUSTOR can also report temperature and RAID over SNMP 2c. Virtual and cloud drives are shown separately.
- **Problems in plain words** – what is wrong and what to do: a failing, overheating, full or unused drive, a split Windows mirror, an overheating processor.
- **Who is using it** – which programs load the processor, the graphics card and the drives, take the memory or use the network (only the network by program needs administrator permission).
- **Black box** – remembers the last 7 days: the load, the temperatures and the busiest programs, about every 10 seconds, in one file of about 30 MB that stays on the computer. “Settings” shows the graph and the records, saves a copy and opens a saved file. If the computer stops suddenly, the record from before the stop is kept separately and one line on the home screen leads to it. It can be turned off, which also deletes the file.
- **Several computers** – off by default. Each computer writes its state to a shared or synchronised folder of your choice and shows the others on one page. You are told when one of them has a problem or goes silent without being switched off normally.
- **On your phone** – off by default. Shows this computer in the browser of your phone through your own [Tailscale](https://tailscale.com) network, for viewing only. Scan the QR code in “Settings” and add the page to the home screen. The same page (and the window) can switch to your other computers that have “On your phone” turned on.
- **Stop a program** – close it normally, force it to stop, or lower its priority. The program is matched by name and start time, not only by number. Processes that Windows, the antivirus or virtual machines need are protected.
- **Temperatures** – graphics card and NVMe drives directly; processor, fans and ordinary drives through an optional service.
- **Seven views**, from a simple one without graphics to animated 3D scenes. The animated ones speed up with the load and show an overloaded or faulty part in their own way; “No motion” stops them. Nothing is drawn while the window is minimized or only the icon next to the clock is visible.
- **21 languages** – the language chosen in the installer becomes the language of the program.
- **Quiet automatic updates** – one small check a day; only a file signed by MaxaSoft is installed, with automatic return to the previous version if the new one does not start.

## On your phone

The connection goes through [Tailscale](https://tailscale.com), which is free for personal use. There is no server of ours in between and nothing is opened to the internet.

1. Install Tailscale on the computer and sign in, for example with your Google account.
2. In “Settings” turn on “On your phone”. If a button for HTTPS appears, press it and allow HTTPS.
3. Install Tailscale on the phone from Google Play or the App Store, sign in with the same account and turn it on.
4. Scan the QR code with the phone’s camera or open the address in its browser.

**Install the page as an app:**

- Android: open the page in Chrome and choose ⋮ → “Install and create shortcut” → “Install”. In older versions the item is called “Add to Home screen”.
- iPhone: open the page in Safari and choose “Share” → “Add to Home Screen”, leave “Open as Web App” turned on and tap “Add”.

The program listens only on this computer (127.0.0.1:47816); Tailscale passes the page on over HTTPS. Only the Tailscale user who owns the computer gets an answer, and the page can only read. Because of HTTPS, the computer’s name in Tailscale appears in the public list of certificates (Certificate Transparency). Turning the option off or uninstalling the program removes the address from Tailscale.

## The temperature driver

Windows has no built-in way to read the processor temperature. The optional service (Settings → “Temperatures and fans” → “Turn on”) uses [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) and the signed open-source driver [PawnIO](https://pawnio.eu). Windows asks for administrator permission once, and again if a later version changes the service.

- **FACEIT anti-cheat blocks this driver.** Do not turn the service on if you play games that use FACEIT.
- PawnIO stays when the service is removed, because other programs may use it. Remove it from “Installed apps”.
- Without the service everything else works.

## Windows SmartScreen

The program is new, so SmartScreen may not know it yet and may show a warning although the installer is signed. Check that the publisher is “Open Source Developer OGNYAN GEORGIEV ZDRAVKOV” and choose “More info” → “Run anyway”. The SHA-256 of the installer is on the website.

## Privacy

No telemetry and no account. Once a day the program asks maxasoft.app for a new version and sends only its name and version. If you turn on “Several computers”, the computer name, load, temperatures, drives and problems are written to the folder you choose – never names of programs or files – and anyone who can open that folder can read them. If you turn on “On your phone”, your phone sees the load, the drives, the problems and the names of the busiest programs, through your own Tailscale network. The network measurement counts bytes and never looks at their contents.

## Known limits

- Hardware RAID cannot be recognised yet and is shown in grey. Windows mirrors are recognised.
- On many laptops the fans are not visible.

## How it is built

- `src/MaxaPCStatus.Core` – reading the data, deciding what is a problem, stopping processes, updates.
- `src/MaxaPCStatus.App` – the window (WPF with WebView2); the screen is in `www`, the texts in `www/i18n`.
- `src/MaxaPCStatus.Service` – the optional temperature service. It only reads.
- `node build.mjs` – tests, program and installer (.NET 10 SDK, Node.js, Inno Setup 6 or 7). The last step signs the update file and needs the private key of MaxaSoft, which is not in this repository.

Third-party components: [installer/THIRD-PARTY.txt](installer/THIRD-PARTY.txt).

---

## Български

Безплатна програма за Windows с отворен код, която показва здравето и натоварването на компютъра на един екран, казва с прости думи какво не е наред и спира програмите, които го бавят.

- **Лиценз:** MIT · **Издател:** MaxaSoft · подписана със сертификат Certum Open Source Code Signing
- **Сайт:** https://maxasoft.app/windows/maxapcstatus/
- **Спиране на програма** – нормално, принудително или с намален приоритет. Процесите, без които Windows, антивирусът и виртуалните машини не могат, са защитени.
- **Видеокарти** – всяка се вижда отделно, с натоварването и програмите, които я ползват. Ако има вградена и отделна карта, избирате на коя да работи всяка програма. При махане на програмата изборът се връща, както е бил.
- **Мрежови дискове, NAS и облачни дискове** – място и връзка, а за Synology, QNAP и ASUSTOR – и температура и RAID през SNMP 2c.
- **Температури** – за процесора, вентилаторите и обикновените дискове се включва услуга с драйвера PawnIO. **Защитата FACEIT блокира този драйвер**, затова не я включвайте, ако играете игри с FACEIT.
- **SmartScreen** – програмата е нова и Windows може да покаже предупреждение. Проверете издателя „Open Source Developer OGNYAN GEORGIEV ZDRAVKOV“ и изберете „Повече информация“ → „Изпълни въпреки това“.
- **Поверителност** – без телеметрия и без регистрация. При проверката за обновление се изпращат само името и версията.
- **Черна кутия** – помни последните 7 дни: натоварването, температурите и програмите, които товарят най-много. Ако компютърът спре внезапно, записът отпреди спирането се пази отделно. Файлът остава на компютъра и се изтрива, когато черната кутия се изключи.
- **Няколко компютъра** – по подразбиране е изключено. Всеки компютър записва състоянието си в обща или синхронизирана папка по ваш избор и показва другите на един екран. Записват се името на компютъра, натоварването, температурите, дисковете и проблемите, никога имена на програми или файлове.
- **На телефона** – по подразбиране е изключено. Показва компютъра в браузъра на телефона ви през вашата собствена мрежа в Tailscale, само за гледане. Инсталирайте Tailscale на компютъра и на телефона с един и същ профил, включете „На телефона“ в „Настройки“, разрешете HTTPS, ако програмата го поиска, и сканирайте QR кода. После инсталирайте страницата като приложение: на Android в Chrome с ⋮ → „Инсталиране и създаване на пряк път“, на iPhone в Safari със „Споделяне“ → „Добави към Начален екран“. Заради HTTPS името на компютъра в Tailscale се вижда в публичен списък със сертификати.
- **Следене** – докато се вижда само иконата до часовника, веднъж в минута се проверяват дисковете, огледалото на Windows, свободното място и температурите. При истински проблем Windows показва известие.
