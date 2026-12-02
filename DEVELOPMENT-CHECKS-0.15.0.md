# RMPCS 0.15.0 Help and documentation verification

Documentation-only release: in-app Help (HelpCatalog), README and ROADMAP were brought up to date with v0.14.11 to v0.14.19. No code paths, XAML or preferences changed.

Changes reviewed against the app's actual controls and behaviour:
- New Help article on window, taskbar and tray status options, checked against the Settings switches (Show RMPCS on the taskbar, Ask before exiting RMPCS, Remember window size and position), the exit-confirmation exceptions (session ending, update hand-off), the tray status tips and the Pause automatic care tray item and navigation button.
- New Help article on custom overlay labels, checked against the label editor text, the 48-character limit, Use original name and the 0.14.18 verification notes (64 retained overrides, no provider restart).
- Replaced stale button names (Save preferences, Save appearance, Discard preview) with Save settings and Discard appearance preview, and removed references to the Back buttons removed in v0.14.16.

Validation:
- Release build succeeded with zero warnings and errors for Core, App and Tests.
- Core suite: 1,112 checks passed, including Help catalog consistency (unique titles, page descriptions and cross-references).
- No UI check depends on the changed Help text (the only Help UI check opens Sensor setup troubleshooting, which is unchanged). The full administrator UI suite last ran for v0.14.19 on the same code and passed; it was not rerun for this text-only change.
