# EncodeLab 1.3.0 quality metrics

Run Tests with FFmpeg and FFprobe paths followed by `--ssim2` and the scorer beside the Tests executable. The 12 metric checks passed locally with and without libvmaf. The main suite passed 268 checks with libvmaf. Windows packaging runs the metric checks with the release scorer.

# EncodeLab 1.2.1 frame alignment checks

Run the Tests project with the paths to FFmpeg and FFprobe followed by `--alignment`. For 23.976, 24, 25, 29.97 and 60 fps, decode a B-frame source from the beginning and compare the 22–24 second interval to the FFV1 reference and lossless samples by per-frame hashes. Expected counts are 48, 48, 50, 60 and 120. Compare x264 scores against both source and reference. Check timeline and cached scores for each frame. Verify both viewer inputs contain only video and saved samples retain their audio.

FFmpeg 7.1.6 passed with SSIM and PSNR. FFmpeg N-130566 also passed with libvmaf. These checks cover the files supplied to the viewer. Actual playback in the originally affected viewer remains unverified.

# EncodeLab 1.1.0 verification

The .NET 10 Release build passed with warnings treated as errors. The FFmpeg integration run with `--hdr-model` passed 200 checks. Decoded PQ and HLG FFV1 references matched their sources. The experimental Netflix HDR VMAF model scored 72.219253 on the generated PQ encode. This test does not establish thresholds for movies or HLG and does not change app scoring.

The Profile 8.1 audit passed 259 frames of a remux and rejected a 74-frame truncated copy. With dovi_tool 2.3.4 and MEL/FEL metadata fixtures from quietvoid/dovi_tool, mode 2 conversion retained 259 RPUs and identical decoded base pictures for both generated streams. An additional muxed fixture reported RPUs on only 257 of 259 decoded frames. RPU counts alone cannot confirm alignment. Real dual-layer playback and HDR display accuracy remain open.

The Windows smoke test in Tests/HdrCompare.ps1 generates a PQ pair and checks that Video Compare opens a responsive window. It requires a Windows desktop, RUNNER_TEMP and the .NET 10 SDK.

# EncodeLab 1.0.0 verification

The Windows desktop project cross-compiled in Release configuration with the .NET 10 SDK on Linux. The FFmpeg integration suite reported 197 passing checks with FFmpeg N-130314-g0fdbea2f63 and libvmaf. It covered generated media with multiple audio streams, mid-clip trimming, video payload sizes, history updates, HDR metadata checks, stream copy, SDR tone mapping, PQ and HLG metrics. Profile 7 eligibility used simulated metadata only. Test real Dolby Vision material and monitor concurrent hardware encodes before relying on them for archival work.

# EncodeLab 0.6.0 verification

The Windows x64 app cross-compiled on Linux with warnings treated as errors. Linux software checks passed with FFmpeg 7.1.6 (150 checks) and FFmpeg 7.0.2 static with libvmaf (139 checks). Counts include repeated tests. New cases cover single and multiple intervals, ties, incomplete candidates, preset expansion, the candidate limit, numeric bounds, color direction and CSV quoting.

Windows checks include column sizing, visibility, combined filters and resetting the color range in --check-layout. Manual checks remain for dragging sliders, opening samples and Explorer, CSV import in Excel, display scaling, hardware encoders and external viewers.

# 0.5.5 column controls

The Windows x64 build was cross-compiled on Linux. The Windows layout test includes manual sizing and visibility restoration for both tables. Mouse interactions and preference persistence across Windows launches still require Windows testing.

# EncodeLab 0.5.3 verification

The .NET 10 SDK cross-compiled the self-contained Windows x64 WPF app on Linux with warnings treated as errors. FFmpeg 7.1.6 passed 140 checks and FFmpeg 7.0.2 static with libvmaf passed 128 checks. Counts include repeated checks across builds.

The report tests cover two Basic timings of 18.471 and 18.404 seconds for 360 frames, exclusion of the warm-up, separate display groups, independent medians, the change in elapsed time, numeric ordering, empty data and six-column tab-separated output with Turkish decimal formatting.

The Windows --check-layout routine includes narrow and wide report layouts, a numeric sort, toggle behavior, cancellation and switching to GPU diagnostics. It has not been run in this Linux environment. The clipboard and visual appearance still need checking on Windows.

# EncodeLab 0.5.2 verification

The self-contained x64 WPF application cross-compiled on Linux with warnings treated as errors. The Linux tests passed 134 checks with FFmpeg 7.1.6 and 123 checks with FFmpeg 7.0.2 static with libvmaf. Counts include repeated checks.

The libvmaf run used a generated 15-second, 1440 × 1080, 25 fps clip. The test sampled 33 distinct intermediate frame counts before the final 375/375 record. The first read showed 9 frames at 0.61 seconds and 0.59×. The last intermediate read showed 372 frames at 16.61 seconds and 0.90×. These figures verify progress reporting on the test host. They do not predict speed on another machine.

Checks cover stage transitions, a 60 fps clip with synthetic 25 Hz filter timing, absent totals, real score and graph output, and unchanged VMAF percentiles. Windows startup and the extended --check-layout simulation with concurrent jobs still need to run on Windows. Older reports follow.

# EncodeLab 0.5.1 verification

The .NET 10 SDK published the Windows x64 WPF app with warnings treated as errors. On Linux, 119 checks passed with FFmpeg 7.1.6 and MediaInfo CLI 25.04. These include detecting a console PE and the published Windows GUI executable, rejection of a non-executable, two reads of a real report for a generated video with a Unicode path and cancellation before launch.

Windows runtime checks remain open. Test a saved CLI path, inspect and copy the report, then right-click the button to select the GUI edition. Check the saved preference after restarting the app. The Linux run did not launch the Windows GUI.

# EncodeLab 0.5.0 verification

The .NET 10 SDK cross-compiled the self-contained Windows x64 desktop application on Linux with warnings treated as errors. Both Linux software test runs exited successfully. Counts include checks repeated across the two builds.

| FFmpeg build | Checks passed | VMAF |
| --- | ---: | --- |
| 7.1.6 | 113 | Unavailable, fallback tested |
| 7.0.2 static | 102 | Available, per-frame scores tested |

The tests cover percentile interpolation, ties, short sequences, absent scores, history compatibility, recommendations, size thresholds, knee estimates, source details and tab-separated Unicode export with full paths. The libvmaf run compared the percentiles from sample scoring with those derived from a separate frame timeline for the same clip.

The source includes the expanded Windows layout test. Windows startup, interactive controls, DPI, hardware encoders, benchmark overhead, Video Compare and MediaInfo still require runtime checks on Windows. The earlier reports below describe previous builds.

# 0.4.2 benchmark changes

The Windows x64 project cross-compiled on Linux with warnings treated as errors. The local FFmpeg test run passed 92 checks including benchmark schedules, median calculation, speed formatting, interval validation, synthetic video and source-clip encoding with x264, x265, SVT-AV1 and FFV1. The GUI and hardware benchmark paths still require Windows testing. These are functional checks only, not measurements of the user’s hardware.

# 0.4.1 layout changes

The Windows layout check now tests the encoder list at two window widths, with a diagnostic report visible and hidden. Run the Windows workflow or start EncodeLab.exe with --check-layout. These Windows runtime checks have not been executed in the Linux build environment. The encoder core is unchanged from the previous preview.

# EncodeLab 0.4.0 verification

The .NET 10 SDK cross-compiled the self-contained win-x64 WPF application on Linux. The application and test harness compiled with warnings treated as errors.

| Test group | FFmpeg 7.1.6 | FFmpeg 7.0.2 static |
| --- | ---: | ---: |
| Functional checks passed | 69 | 64 |
| Software encoder probes passed | 73 | 46 |

The counts include repeated checks on both builds. Each run exited successfully. Preset probes encode a small synthetic frame with each supported software speed and also exercise quality endpoints at the default speed. These are capability checks, not speed benchmarks.

- Both builds exercised FFmpeg progress, audio copying, sample boundaries, cancellation cleanup, queue state, profiles, option validation, same-clip x264 and x265 target searches, and per-frame SSIM and PSNR. The static build also tested libvmaf. SVT-AV1 presets 12 and 13 on the 7.1.6 installation mapped to 11 and were excluded from that build's speed list.
- Static HDR10 metadata and HLG tags survived the libx265 round trips on short synthetic 10-bit clips. A deliberately altered color-primary tag was rejected. This does not validate dynamic HDR or whole-file metadata consistency.
- The Windows executable includes an icon group and ten icon resources, from 16 through 256 pixels.

No Windows desktop or physical GPU was available for this run. The Windows workflow, UI scale and contrast checks, external viewer launch, hardware encoders and performance benchmark are unverified. No Windows benchmark result is implied. See README.md for the local diagnostics and EncodeLab-TODO.md for remaining checks.
