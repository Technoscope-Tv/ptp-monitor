# Technoscope PTP Monitor · User manual {#baslangic}

Windows 10 / 11 · by Kamil Özgen · Technoscope

![Main window](../ekran/ptp-en-acik.png)

## What is it for? {#ne}

This program listens to the **PTP (IEEE 1588)** clocks on the network: which device is grandmaster, how many masters there are, which domain and profile are used, and whether messages arrive regularly. It was made for quick troubleshooting on SMPTE ST 2110, AES67 and Dante networks.

The program **only listens**. Nothing is sent to the network unless you turn on Master mode. No installation needed.

> This is a troubleshooting tool, not a measuring instrument. It uses Windows software timestamps, so it cannot measure offset at nanosecond level. The "Approx. offset" and "Jitter" columns give an idea at millisecond level.

## Quick start {#hizli}

1. Download and unzip, double-click the exe. Click **Yes** for administrator rights (firewall rule for UDP 319/320).
2. Choose the card connected to the PTP network in **Network card**.
3. If Dante Controller or Dante Virtual Soundcard is running on this PC, tick **"Dante Controller … running"**.
4. Click **Start listening**. The grandmaster and devices appear within a few seconds.

> If Windows shows "unknown publisher": **More info → Run anyway**.

## Network card {#kart}

- All wired and Wi-Fi cards are listed with their IP addresses. VLANs that appear as separate virtual adapters in Windows can be selected too.
- On the selected card the program joins 224.0.1.129 (PTP), 224.0.1.130–132 (PTPv1 subdomains) and 224.0.0.107 (peer-to-peer).
- IP, mask and MAC address are shown below the card.

## Dante and port sharing {#dante}

PTP uses UDP ports 319 and 320. Dante Controller and Dante Virtual Soundcard open these ports too.

- **Box ticked:** ports are opened shared; the program works alongside the Dante software.
- **Box not ticked:** ports are opened exclusively. If another program uses them, the program names it and suggests ticking the box.
- If the ports cannot be opened even in shared mode, another program holds them exclusively; close that program.

## Summary and table {#tablo}

The **summary box** shows the best master per domain according to BMCA: likely profile, grandmaster identity and manufacturer, Priority 1/2, clock class, accuracy, time source, Sync and Announce rate, one-/two-step and number of clients.

**Table columns:**

| Column | Meaning |
|---|---|
| Role | Master (sends Announce), Client (sends Delay_Req / Pdelay), This PC (master mode) |
| Domain | PTPv2 domain number or PTPv1 subdomain (e.g. `_DFLT`) |
| Clock ID / Manufacturer | Clock identity; manufacturer if derived from a MAC address |
| P1/P2, Class, Accuracy | Grandmaster data from the Announce message |
| Sync/s, Ann./s | Messages per second (Delay_Req rate for clients) |
| Approx. offset | Approximate difference between PTP time and this computer's clock. `1970`: grandmaster not set to real time |
| Jitter | Spread of Sync arrival intervals |

- **Green row:** best master of the domain.
- **Red row:** conflicting or silent master.
- **Export to Excel** saves the table as a coloured `.xlsx`; **Clear list** resets the counters.

The likely profile is guessed from domain and message intervals: domain 127 + 4 Announce/s → SMPTE ST 2059-2; domain 0 + 8 Sync/s → AES67 / Dante PTPv2; PTPv1 → Dante default.

## Warnings {#uyarilar}

- **More than one grandmaster:** different grandmasters announce in the same domain. Normally the loser goes passive; if not, a domain/profile setting is wrong.
- **No announce from the master:** no message for 3 Announce intervals (cable, switch, IGMP or GM failure).
- **Clock class:** 248 free-running (no reference), 7/14 holdover, 52/58/187/193 degraded.
- **Sync sparse:** fewer than half the expected Sync messages; possible packet loss or IGMP issue.
- **PTP time 1970:** the grandmaster is not tied to real time. Fine for sync; connect the GM to GPS/NTP for timestamps.
- **Several domains / PTPv1 + PTPv2:** for information; with Dante AES67 mode both appear.

## Logging (long-term monitoring) {#kayit}

Watches the network for a set time and saves the result to files: e.g. 15 minutes, 1 hour or overnight.

1. Click **● Log…**.
2. Choose the **duration** (5 minutes – 24 hours or **Until I stop it**), the **summary interval** (every 1 s – every minute), the **file type** and the **folder**.
3. Click **● Start log**. If listening is off, it starts first.

- While logging, the button shows the elapsed time (**■ 12:08**) and the bottom line shows time and folder. Click the button to end the log early.
- When the time is up the log ends and **listening continues**. Stopping listening or closing the program also ends the log and writes the files.
- **Text (.log):** written live, so the log up to that moment survives an unexpected exit. Each line has date-time, type (EVENT, WARNING, PROBLEM, CLEARED, SUMMARY) and text. A summary per domain is at the end.
- **Excel (.xlsx):** written when the log ends, four sheets:

| Sheet | Content |
|---|---|
| Summary | Start / end, total messages, warning counts; per domain the grandmasters seen, time without a master and in conflict, Sync/s min / average / max, maximum jitter |
| Timeline | At the chosen interval for each domain: grandmaster, P1/P2, class, Sync/s, Announce/s, offset, jitter, masters and clients, status (problem rows coloured) |
| Events | Event log, when warnings started and cleared |
| Devices | All PTP devices seen during the log, first / last seen and message counts |

- When the selected grandmaster changes, the event log gets "Selected grandmaster changed: old → new, offset: before / after"; while logging it also goes to the .log and Excel files and a blue row is added to the Timeline. The line is written within 3 seconds.
- A warning whose numbers change (e.g. Sync rate) counts as one warning; only its start and end are written.
- Default folder: **Documents\Technoscope\PTP Logs**. The file name contains the start time (e.g. `PTP_log_2026-12-14_101500.xlsx`).
- For long logs (hours) choose an interval of 10 s or more to keep the Excel file small.

## Master (simulator) mode {#master}

Turns the computer into a temporary PTPv2 grandmaster when there is no grandmaster on site yet: it sends Announce, Sync and Follow_Up and answers Delay_Req with Delay_Resp.

1. Start listening first.
2. Choose profile (AES67, ST 2059-2, IEEE 1588 default), domain, Priority 1/2 and class.
3. Click **Start master** and confirm the warning.

- Default **P1 250 / class 248**: a real grandmaster on the network wins.
- If a better master appears, the program goes **passive** and stops broadcasting (BMCA).
- Broadcasting stops when listening stops or the program closes.

> **For tests and labs only.** Software timestamps can make the clock wander by hundreds of microseconds. Do not use on a live production network. Dante devices use PTPv1 by default and follow this mode only with AES67 mode enabled.


## Updates {#guncelleme}

When it starts, the program checks once on the internet whether a new version exists. Without internet it shows nothing.

- If there is a new version, a yellow link replaces "by Kamil Özgen · Technoscope" in the header: **New version vX.Y available · Update**.
- Click it and the program asks first. If you click **Yes**, it downloads the new version into the same folder, starts it and deletes the old exe.
- The program never installs anything by itself. Nothing changes until you click.
- If listening or Master mode is on, stop it first.
- Your settings are kept.
- If the program is in a folder it cannot write to, the release page opens in your browser; download the new zip there.
- The **Check for updates** link at the top right checks at any time and tells you if there is no new version or no connection.
- The **Create desktop shortcut** button at the bottom right puts a "PTP Monitor" shortcut on the desktop. After an update it opens the new version by itself.
- The program never opens twice: clicking the shortcut again brings the open window to the front.
- With **Close button keeps it running next to the clock** ticked, closing the window leaves the program running next to the clock. Click the icon to bring the window back; right-click for **Exit**.
- **Start with Windows** adds a Task Scheduler entry, so there is no permission prompt at sign-in. With **At Windows start, stay next to the clock** it starts without opening the window. Listening does not start by itself.

## Troubleshooting {#sorunlar}

- **No messages:** right card selected? If the switch uses IGMP snooping, is a querier active? Is PTP on another VLAN? Was the firewall rule added (run as administrator)?
- **Port busy:** tick the box if Dante Controller / DVS is running. The program writes the name of the application holding the port to the log.
- **Only clients visible:** the master may be on another VLAN or the switch does not forward Announce/Sync to this port.
- **Large approx. offset:** this computer's clock may be wrong rather than the PTP grandmaster. For comparison only.
- For questions and feedback use the **Contact** link in the program.
