# Online pass target performance

- Compare the published target lists with full pass validation for Ground Pass, First-Time Pass, quick throw and kick-off. Cover both attacking directions and repeat after defender movement.
- Measure 15 calls to each implementation on the same board and report the median in the native result XML.
- Confirm the Editor compiles cleanly. Run the EditMode fixture `OnlinePassTargetPerformanceTests`.
- Compare application heartbeat RTT on two EOS clients while idle, sweeping Ground Pass targets, confirming a pass and repeating with First-Time Pass.

The host rebuilds legal actions as part of its per-frame capture. Ground Pass and First-Time Pass were calculating interception risk for each candidate even though action publication only used the validity flag. Quick throw and kick-off also use the Ground Pass target enumerator. Long Ball and High Pass cache their full target lists by board state, so they do not repeat that geometry on every capture.

The target enumerator now uses the same capsule overlap rule on defender-occupied cells. Selected-target validation still supplies the ordered path and danger information. The network publication cadence, peer hover and motion presentation use their existing paths.

## Windows Editor results

| Target selection | Median full validation | Median optimized enumeration |
| --- | ---: | ---: |
| Ground Pass | 413–459 ms | 6.49–6.66 ms |
| First-Time Pass | 76–90 ms | 1.74–1.93 ms |
| Quick throw | 521 ms | 1.28 ms |
| Kick-off | 726 ms | 9.11 ms |

Unity 6000.5.3f1 compiled cleanly. EditMode passed 6 cases with zero failures or skips. Native results are at `TestResults/GameplayRegression/Runs/20261129T215659773Z/results.xml`. The benchmark measured CPU time for target enumeration. Paired EOS heartbeat RTT remains to be measured.

PlayMode passed the Ground Pass-to-First-Time Pass continuation in both attacking directions and the Intermediate Ground Pass peer hover preview. There were zero failures or skips. Native results are at `TestResults/GameplayRegression/Runs/20261129T215830809Z/results.xml` and `TestResults/GameplayRegression/Runs/20261129T215924914Z/results.xml`.
