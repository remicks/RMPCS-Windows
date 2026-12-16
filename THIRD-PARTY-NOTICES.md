# Bundled font notices

RMPCS includes unmodified Barlow, Rajdhani, Atkinson Hyperlegible, Lato, Poppins, Hind, PT Sans and Oxygen font files, with Regular and SemiBold or Bold faces. These are application resources; RMPCS does not install them into Windows or download fonts at runtime.

All eight families are distributed under the SIL Open Font License 1.1. Copyright notices and full license terms are preserved in OFL-barlow.txt, OFL-rajdhani.txt, OFL-atkinsonhyperlegible.txt, OFL-lato.txt, OFL-poppins.txt, OFL-hind.txt, OFL-ptsans.txt and OFL-oxygen.txt, included with the installed/portable application and embedded in its resources.

Source: https://github.com/google/fonts/tree/06bfe0d62a98375cb09c942fa18e68bd32cff057/ofl

Since v0.13.13 RMPCS also includes unmodified static Regular and SemiBold faces of five minimal families, each under the SIL Open Font License 1.1, with full terms preserved in the named license file:

- Outfit (OFL-outfit.txt): https://github.com/Outfitio/Outfit-Fonts/tree/902773808eb372f70fb34e8946dd1ffe604efc79
- Sora (OFL-sora.txt): https://github.com/sora-xor/sora-font/tree/7f9a9c5d0ccd1c099cfac420aa27133df1c5fdc4
- IBM Plex Sans (OFL-ibmplexsans.txt, from packages/plex-sans/LICENSE.txt): https://github.com/IBM/plex/tree/2e90fe366fdc27c12682db13e5aa20ded3d90908
- Source Sans 3 (OFL-sourcesans3.txt, from LICENSE.md): https://github.com/adobe-fonts/source-sans/tree/87b37a2daaed80fcb8e8ccb0085c4d72ddade12e
- Montserrat (OFL-montserrat.txt): https://github.com/JulietaUla/Montserrat/tree/555facfb2a18c72c3c0380f0d9c0f060453a9058
- Space Grotesk (OFL-spacegrotesk.txt): unmodified static Regular and Bold from DegenHub [pinned family-library copy](https://github.com/remicks/DegenHub/tree/05c1fe9afdb62dd93116cdf59d9dcd9e1ab5adca/src/DegenHub.App/Assets/Fonts).

- Inter (OFL-Inter.txt): the unmodified Regular and Bold static TTF files from the [official Inter 4.1 release](https://github.com/rsms/inter/releases/tag/v4.1).
- Bowlby One, Rubik Mono One, Bungee, Chicle, and Shrikhand (each with its matching OFL notice): the canonical unmodified suite-library copies from the [SimpLoader VI 4daab223 source](https://github.com/remicks/SimpLoaderVI-Windows/tree/4daab223).
- Shared botanical wallpapers: the canonical four existing SimpLoader VI images; asset provenance is kept with the sources. User file paths are never loaded.

The source bundle includes the original font files and licenses under Assets/Fonts. SOURCES.json records the pinned upstream paths and integrity hashes. The fonts are not sold separately; their designers do not endorse RMPCS. The Windows system font option uses fonts provided by Windows, which are not redistributed by RMPCS.

# Optional sensor components

The standard editions do not bundle sensor binaries or a driver. Since v0.14.1, offline-portable and offline-setup carry the unmodified official optional packages. Users explicitly review setup before any driver runs. Online editions download these same packages through the shared installer/Settings review. The offline-portable Redist/Sources directory supplies pinned upstream LHM, PawnIO, PawnIO.Modules and PawnPP sources, with source revisions recorded in PROVENANCE.json; the PawnIO.Setup repository snapshot contains release metadata only. Full license notices accompany Redist, and offline setup embeds those source/license materials as the RedistSources resource. The companion offline-portable archive is available on the same release page. Versions and hashes are fixed in SensorComponents.cs; SENSOR-SECURITY.md describes verification and residual risks. No upstream endorsement is implied.

- LibreHardwareMonitorLib 0.9.6: MPL-2.0. Copyright LibreHardwareMonitor/OpenHardwareMonitor contributors. Source and license: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/v0.9.6 . Embedded PawnIO.Modules use LGPL-2.1; module source: https://github.com/namazso/PawnIO.Modules . Upstream full notices and MPL text are included alongside the app as LibreHardwareMonitor-MPL-2.0.txt / LibreHardwareMonitor-THIRD-PARTY-NOTICES.txt (source: Assets/SensorLicenses).
- PawnIO 2.2.0 official setup: https://github.com/namazso/PawnIO.Setup/releases/tag/2.2.0 . PawnIO driver copyright namazso; GPL-2.0-or-later with the author's device-IO-control linking exception. Source, COPYING and full exception: https://github.com/namazso/PawnIO . GPL text and the author's license/exception statement are included alongside the app as PawnIO-GPL-2.0.txt / PawnIO-license-and-exception.txt (source: Assets/SensorLicenses). The exception does not extend to arbitrary Pawn modules; RMPCS uses the library's existing reviewed modules.
- Optional managed DLLs taken unchanged from the official LHM .NET 10 archive: DiskInfoToolkit 1.1.2, BlackSharp.Core 1.0.7, RAMSPDToolkit-NDD 1.4.2, HidSharp 2.6.4, Mono.Posix.NETStandard 1.0.0, System.Management 10.0.3 and System.IO.Ports 10.0.3. Their respective upstream package metadata/licenses are available at https://www.nuget.org/packages/DiskInfoToolkit/1.1.2 , https://www.nuget.org/packages/BlackSharp.Core/1.0.7 , https://www.nuget.org/packages/RAMSPDToolkit-NDD/1.4.2 , https://www.nuget.org/packages/HidSharp/2.6.4 , https://www.nuget.org/packages/Mono.Posix.NETStandard/1.0.0 , https://www.nuget.org/packages/System.Management/10.0.3 and https://www.nuget.org/packages/System.IO.Ports/10.0.3 . Full upstream LHM third-party notices are supplied for reference, including notices for GUI dependencies which RMPCS does not load.

These optional packages retain their upstream terms and are not relicensed by RMPCS. RMPCS's security pins intentionally reject modified binaries in the normal elevated app; users can review/build this repository and the linked upstream source independently.

## Optional PresentMon frame capture

PresentMon 2.6.0 standalone console (Intel / GameTechDev), MIT license. Official source: https://github.com/GameTechDev/PresentMon/tree/v2.6.0 . Download is optional and not bundled or run automatically. The complete license is included in PresentMon-LICENSE.txt. See GAMING-MONITORING.md for the pinned digest, collection scope and limitations.
