# Offline DLC enforcement verification

- Use the Entitlements window to enable **Enforce DLC in offline setup**.
- Run EditMode fixture `OfflineDlcEnforcementTests` against the authored setup and Campaign screens and a disposable World Cup save.
- Use the same window to check the base-only, owned, revoked and unknown states. Verify playing an active match can continue.
- For broader manual verification, reopen an existing offline match and a World Cup campaign, then check new selections and the next saved World Cup fixture.
- Packaged validation should show 0.14.7 and the existing unrestricted UI. Run an online host–guest smoke test with the same build on both machines.
