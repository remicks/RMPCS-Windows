# v0.14.10 development checks

Base source: GitHub main `c770473432f4ca1756859bdc49557c7a89a5b2b2` (v0.14.9).

Implemented requested items 1, 2, 5, 6 and 8: app inventory, interactive disk results, startup explanations/signature inspection, cache category/path previews with two additional fixed layouts, and report-only third-party updates. Versioning defaults to incrementing only the third component; see AGENTS.md.

Completed locally:

- Release app build/publish, without warnings or errors.
- 936 core checks, including executable resolution refusing ambiguous/network/relative commands, inventory search/estimate semantics and cache explanations. Existing cleanup safeguards remain covered by fixtures.
- 21 synthetic UI checks covering inventory filtering/details/navigation, numeric disk sorting/partial coverage/drill controls, cache eligible paths and consumed-preview state, startup explanations, and test-mode prevention of real reads/deletion/launches.
- Six reader checks covering a fixed output fixture, pre-cancelled requests, actual child termination at a deadline, cancellation, bounded output overflow, and fixed WinGet list-only arguments.
- Live desktop inventory returned available registrations and explicitly reported two unreadable registry locations. Packaged-app enumeration returned Access denied in this environment, displayed as unavailable while keeping desktop results. App names and paths were not saved in the test report.
- MSI payload verification and 80 installer version/upgrade/condition/corruption checks, without installing anything.
- Setup and portable bootstrap self-checks: 33 and 32 checks, without downloads, installation or launching the application.

VM validation still required before publication:

- Upgrade from the previous release, launch/UAC behavior and preserved preferences.
- Full registry/MSIX app coverage under the VM's administrator identity; search, sorting and reported metadata compared with Windows.
- Disk drill-down, parent navigation, cancel/partial results and skipped links on known test folders.
- Signed/unsigned startup executable inspection and ambiguous commands; never run the selected target.
- Cache review and permanent removal using disposable fixtures/VM data, with closed/running Brave and Code Insiders cases. No personal cache cleanup occurred during development checks.
- WinGet availability/source setup, agreement-required and unavailable-source cases, report cancellation and successful listings. No real third-party updates were installed or update queries run during development checks.

Builds are local test artifacts. No GitHub push or publication was performed for this version.
