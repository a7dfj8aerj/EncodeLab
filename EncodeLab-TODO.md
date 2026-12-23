# EncodeLab · Version history and to-do list

Checked items are implemented. Open items track planned work and verification.

## Planned improvements

- [ ] Evaluate GPU scoring speed and accuracy against CPU results on an RTX 5080.

## 1.3.0

- [x] Add independent quality metric switches and bundle an optional CPU SSIMULACRA2 scorer for SDR in both Windows packages.
- [x] Score aligned frames and cache results for Quality graph.
- [x] Include SSIMULACRA2 Mean, P5 and P1 in history, filters, color scales and exports. Preserve negative scores.
- [x] Support SSIMULACRA2 targets in Match quality and minimum-score recommendations.

## 1.2.1

- [x] Use the same input trim for samples, FFV1 references and quality analysis. Avoid losing the final frame at fractional rates.
- [x] Use video-only inputs for Video Compare. Preserve the audio in saved samples. Check all frames at 23.976, 24, 25, 29.97 and 60 fps with B-frames and copied or re-encoded audio.
- [ ] Confirm the original one-frame report in the affected Video Compare version on Windows.

## 1.2.0

- [x] Run Match quality with a single candidate and one or more clips. Show Find quality for one candidate and Compare for multiple candidates. Report the closest tested setting meeting the floor on every clip or explain when no setting qualifies.

## 1.1.0

- [x] Center the tab help icon and prevent clipping.
- [x] Generate 10-bit FFV1 references for compatible HDR samples.
- [x] Add an optional Dolby Vision stream-copy frame check and test Profile 8.1 timing.
- [x] Evaluate native HDR VMAF on PQ fixtures.
- [x] Change the default Sample history column order to VMAF Mean → VMAF P5 → VMAF P1. Keep each value and filter paired with its percentile.

## Documentation

- [x] Link the [FFmpeg.party SVT-AV1 guide](https://ffmpeg.party/guides/av1/) from GUIDE.md and the libsvtav1 encoder help. Label the settings as third-party recommendations.

- [x] Keep the README focused on setup and the first comparison. Record version changes here and keep detailed instructions in the [user guide](GUIDE.md).

## Windows testing

- [x] User tested EncodeLab on a laptop running Windows 11 26H2.
- [x] User tested EncodeLab on a desktop running Windows 10 22H2.

## 1.0.0

- [x] Fix silent batch test samples. Include the selected audio streams in each sample, copy the original audio by default and honor explicit exclusions. Verify audio sync for clips starting mid-video. Keep video-only size comparisons consistent.
- [x] Add independent audio settings for every source track in full encode jobs. Allow copy (default), exclude or re-encode with individual codec, bitrate and channel settings. Save each job's track choices in the queue and verify them against the output.

- [x] Extend AV1-style batch checkboxes in the Speed preset dropdown to H.265 (libx265), H.264 (libx264) and all other encoders with multiple presets. Update the Batch presets summary and test count automatically while keeping the single-encode preset independent.

### HDR and Dolby Vision

- [ ] Verify Profile 7 handling with real dual-layer MEL and FEL media and check playback on an HDR display.

- [x] Detect Dolby Vision profile, level, layers, HDR10 compatibility and HDR10+ separately. Leave MEL/FEL classification unknown when unverified. Explain unsupported modes and missing metadata.
- [x] First priority — add an HDR processing selector with original video stream copy and verified HDR10 base-layer encoding for compatible Profile 7 sources. Require explicit confirmation before discarding the enhancement layer and Dolby Vision metadata. Never silently fall back to HDR10.
- [x] Verify output bit depth, primaries, transfer, matrix, range, mastering display, MaxCLL and MaxFALL against the source. Check that copied streams retain Dolby Vision and that HDR10 outputs have no stale Dolby Vision signaling.
- [x] Document the Profile 7 to 8.1 investigation and enhancement layer loss in the guide.
- [x] Offer explicit HDR-to-SDR tone mapping with appropriate SDR output tags.
- [x] Add native HDR-domain PSNR and SSIM, separately labeled VMAF after identical tone mapping of both inputs, and document score limitations. Keep these results distinct from ordinary SDR measurements.

- [x] Separate Auto select results from HDR compatibility warnings. Show the number of clips selected after scanning. Keep the encoding restriction visible separately and identify the exact failing HDR check, including detected dynamic metadata or missing color tags, without bypassing verification.

- [x] Add a “Parallel jobs” selector to Queue for full encodes, separate from sample batch concurrency. Default to one job at a time. Start the next waiting job when a slot opens, show progress per active encode and save each successful result to history independently.

- [x] Save each successfully completed queue encode in Sample history before removing it from the queue. Label it as a full encode and retain source and output paths, settings, size, completion time and elapsed time across restarts. Offer to calculate VMAF against the original without blocking the next job. Keep the entry if scoring is declined, cancelled or unavailable, and allow scoring later.
- [x] Add Export graph data to Quality graph with CSV and JSON options. Export the visible series with sample identifiers, encoder settings and metric names. Include frame numbers, timestamps and scores for timelines, or size or bitrate and quality for comparison plots. Reuse existing graph data without reanalysis.
- [x] User confirmed tool downloads display progress and transfer speed.
- [x] Show estimated time remaining alongside download progress and speed. Use a rolling average and show a dash until a reliable estimate is available.

- [x] Give “Add to queue” the same blue button style as “Run batch” (planned rename to “Test batch”), including hover, pressed and disabled states.

- [x] Rename the “Run batch” button to “Test batch” without changing its behavior.

- [x] Fix missing hover tooltips on the main window and Sample history screen. Check toolbar buttons, sample and batch actions, tabs, column filter icons, history actions and output controls. Explain what each action does and why disabled controls are unavailable. Use external language strings and verify mouse hover and keyboard focus in both themes.

- [x] Show a small vendor logo at the right end of each hardware encoder row in the main and benchmark encoder dropdowns. Use Intel for QSV, NVIDIA for NVENC and AMD for AMF. Keep encoder names left-aligned and software encoder rows logo-free. Check visibility in both themes and at different DPI settings.

- [x] Remove “About EncodeLab” from the ? (Help) menu. Keep the other help entries unchanged.

- [x] Add **Save as text** to the MediaInfo CLI report window. Save the full displayed report as UTF-8 with the original formatting and suggest `VideoName.txt` in the Save As dialog.

- [x] User confirmed right-click graph plotting works in Sample history.
- [x] Benchmark patterns and previews tested on Windows. User confirmed they work.

## 0.9.0 preview

- [x] Nine benchmark patterns and scaled previews.
- [x] Publish release highlights from releases/v0.9.0.md. Add a corresponding file for each future version.
- [x] Add an **Enable warm-up** checkbox to Benchmark, checked by default. When unchecked, skip the preliminary run and include the first run in results. Update run count, total video duration, progress and report for both modes. Keep the requested number of timed repeats unchanged.

- [x] Show downloaded size, total size and transfer speed while downloading tools, for example 84 / 252 MiB · 12.4 MiB/s. Refresh at most a few times per second using the existing download byte counter.

- [x] Add a Help menu with First comparison, User guide, GitHub repository, Releases and Report an issue. Link to the guide for the installed release, with the bundled GUIDE.md available offline.
- [x] Show a small ⓘ button for the active tab only when space permits. Hide it before it crowds controls, wraps tab labels or adds a row. Keep F1 and Help → Current tab available at every width. Open a collapsible explanation with a practical example and a guide link without disturbing selections or running jobs.
- [x] Add short, keyboard-accessible explanations for quality controls, presets, VMAF Mean/P1/P5/Lowest, sample recommendations, audio modes and graph caching. Store in-app help in the external language files.

- [x] Add **Plot selected in Quality graph** to the Sample history right-click menu. Right-clicking any selected row must preserve the full multi-selection. Open the Quality graph tab and immediately plot all selected samples using the existing plot settings and cache.

- [x] Sort visible samples in the Quality graph tooltip by VMAF at the hovered frame, highest first. Update as the pointer moves, put missing scores last and preserve sidebar order.

- [x] User confirmed Sample history CSV export works in v0.7.0.

- [x] User confirmed Sample history import works in v0.7.0.
- [ ] Confirm that importing the same list twice adds no duplicate rows.

- [x] User approved the v0.8.1 theme changes.
- [x] User verified DPI scaling between 100% and 200%.
- [x] User verified CSV compatibility with Excel.
- [x] User verified external tool downloads and automatic configuration.

## 0.8.0 preview

- [x] Enable Per-Monitor V2 and refresh layout on DPI changes.
- [x] Start with Supported only checked. Allow showing all encoders.
- [x] Discover tools beside EncodeLab and FFmpeg. Add optional downloads from GitHub for FFmpeg and Video Compare and from MediaArea for MediaInfo CLI.
- [x] Recognize dropped video-compare.exe and MediaInfo.exe (GUI or CLI) before video handling, even when FFmpeg is unset. Validate and save the corresponding tool path without asking for FFmpeg or reopening a picker. Preserve the loaded video and keep the previous tool path if validation fails.

- [x] Recognize a dropped ffmpeg.exe before video handling, even on first launch. Use the dropped path for FFmpeg setup without reopening the file picker. Check for ffprobe.exe beside it, explain any validation failure and preserve the current video and last working tool selection. Keep the setup prompt for video drops when FFmpeg is missing.

- [x] Condense the Quality graph sidebar. Size it to fit the legend and metrics, remove repeated CRF labels and give unused width to the plot. Add a Show legend toggle outside the sidebar so users can hide it for a full-width graph and restore it without losing zoom, position or curve selections.

- [x] Quality graph — show the nearest frame number alongside its timestamp and score when hovering over a timeline curve.
- [x] Disable the timeline slider whenever the full horizontal range is visible, including after Reset view. Enable it only when there is room to pan.
- [x] In the Quality graph sidebar, keep each sample's lowest single-frame VMAF visible alongside Mean, P1 and P5, even during hover. Show its frame number and time in parentheses, for example “Lowest VMAF 89.42 (frame 137, 00:00:05.440)”. Use the same frame numbering and time reference as the hover readout.

- [x] Improve the **Profiles & options** tab. Review the layout and make profile management and encoder options easier to find and use.

- [x] Make the main tabs from Sample history through Audio more pronounced. Increase spacing and clickable padding, highlight the active tab with a contrasting background and accent underline, and distinguish hover and keyboard focus in both light and dark themes. Keep labels readable at narrow window widths.

- [x] Add Clip-style checkbox filters to the Video encoder and Preset headers in Sample history. List distinct values and support multiple selections, Select all, Select none and Reset. Match any checked value within each column and combine both filters with Clip, text and numeric filters. Include both in Clear filters.

- [x] Hide the existing FFmpeg location column by default in Sample History. Add FFmpeg version and FFmpeg encode command columns, also hidden by default. Capture the version and exact command used for each sample at encode time. Show a dash when unavailable in older history. Expose all three in Columns, preserve saved visibility choices and restore hidden defaults on Reset all.

- [x] User verified mixed-GPU filtering in v0.7.0 on both the laptop and desktop.
- [ ] Verify the 0.7.0 controls on Windows, including disconnected shares, per-PC recovery and multi-track audio.
- [x] User confirmed frame-cache reuse works after restarting EncodeLab.

## 0.7.0 preview

- [x] **Audio options for full encodes (high priority).** Show source tracks and provide Copy original, Encode and No audio modes.
  - [x] Default to Copy original for all source audio tracks when unspecified, including existing jobs. Use FFmpeg stream copy (`-c:a copy`) without re-encoding. Warn about incompatible tracks instead of silently converting or dropping them.
  - [x] In Encode mode, list audio encoders available in the selected FFmpeg build and show applicable bitrate or quality, sample rate and channel settings. Keep source rate and channels where supported.
  - [x] Offer No audio (`-an`) to omit audio entirely. Disable encoder settings for Copy and No audio. Handle silent sources and preserve track language and default flags where possible.
  - [x] Save choices per queue item and verify default copy, conversion and omission with single-track, multi-track and silent sources.

- [x] **Recover saved paths when running from a network share.** Detect UNC and mapped-drive launches. Check paths in the background and show the original location with Retry and Browse when unavailable. Store relative paths for samples inside the portable folder. Let users confirm a per-PC folder mapping to relink older history in bulk, preserving subfolders and the original PC's paths. Prompt for a trusted FFmpeg and ffprobe location on each PC if unavailable. Test from two PCs and with a disconnected share.

- [x] Add **Show supported encoders only** beside the video encoder selector. Keep software encoders visible and offer a way to show all detected hardware encoders.
  - [x] Run a short local test for each hardware encoder when selecting a new FFmpeg build. Reuse **Check GPU presets** results and refresh the dropdown after a scan.
  - [x] Cache results per FFmpeg build, GPU and driver. Refresh when any of these change and provide a manual rescan.
  - [x] Show a compatibility table in **Encoder details** with supported, partially supported, unsupported, untested and temporary failure states. Show per-preset details and error reasons. A single failed preset or temporary error should never permanently hide an encoder.
  - [x] Handle mixed-GPU setups. When AV1 AMF reports error 30, keep working H.264 and HEVC AMF encoders and AV1 NVENC available.

- [x] Fix **Auto-adjust columns** in Sample History. Measure visible content and distribute spare width to truncated names, clip labels and results before shrinking anything. Keep the FFmpeg path compact. Verify resizing, maximizing, filtering and hiding columns with long filenames.
- [x] Add a **Clip** header filter with Excel-style checkboxes for distinct start times and durations. Allow one or several clips, Select all and Reset. Distinguish sources with matching timestamps. Combine with text and numeric filters.
- [x] Improve **Quality graph** readability. Add mouse-wheel zoom around the pointer, horizontal panning, a timeline slider and Reset view. Keep axis labels and hover scores legible in both themes.
- [x] Give each sample a show/hide checkbox in the legend and display VMAF Mean, P1 and P5 beside its encoder, preset and quality. Show a dash for missing values. Keep the selected curves and zoom when toggling visibility.
- [x] Save per-frame metric values and timing information during sample analysis. Reuse the data across plots and restarts. For older samples, offer a one-time analysis for missing data and save the result. Invalidate stale data when inputs or scoring settings change. Verify that zoom, pan, reset and toggling curves start no FFmpeg processes.

## Later

- [ ] Expand Auto select with Quick (current 7-window limit), Balanced (30–60 windows, proposed default) and Deep (100–300 windows). Let users choose the clip count and show why each interval was selected. Use FFmpeg statistics to sample typical footage, high motion, fine detail, dark scenes, grain, low-motion dialogue candidates and rapid cuts. Avoid overlapping clips and reuse the same intervals across tests.

## 0.6.0 preview

- [x] Add numeric filters, color scales, sample and folder shortcuts, CSV, multi-preset candidates and deterministic recommendations with clip and run scope.
- [x] Include the 0.5.4 and 0.5.5 column controls in the GitHub source.
- [x] User verified that opening prior history works, clicking a sample name plays the video and clicking its path opens the folder.
- [ ] Check slider dragging, selected row contrast, and saved column layouts on Windows.

## 0.5.5 preview

- [x] Add visibility checkboxes, editable widths and a reset option for Sample history and benchmark columns. Remember each table’s layout.

## 0.5.4 preview

- [x] Allow manual column widths narrower than the Sample history headers.

## 0.5.3 preview

- [x] Replace the benchmark text block with a sortable results table, visible units, separate medians and the change in elapsed time for Basic vs Details.
- [x] Fit the benchmark report to the available width. Add tab-separated report copying, retain the activity log and keep the warm-up separate.
- [ ] Check the results table and copying on Windows, including scaling, dark and light themes, numeric sorting and switching to GPU diagnostics.

## 0.5.2 preview

- [x] Read live FFmpeg progress during quality measurement. Give each job independent frames, speed, total elapsed time and analysis time. Preserve encode-only timings in history.
- [x] Include quality measurement in batch percentage and display analysis progress for Match quality and timeline graphs.
- [ ] Verify the live footer during concurrent scoring, cancellation and completion on Windows.

## 0.5.1 preview

- [x] Recognize GUI and command-line editions of MediaInfo. Show the CLI report in a separate, copyable window and support changing the executable with right-click or Shift+click.
- [x] User verified that both the MediaInfo CLI and GUI editions work on Windows.

## 0.5.0 preview

Checked development items are implemented. Windows runtime checks are tracked separately.

- [x] Build a self-contained Windows x64 preview and run the software tests with two FFmpeg builds.
- [ ] Check the responsive source details, AV1 preset spacing, long paths, saved widths and both sorting arrows in normal and maximized windows at multiple DPI settings in light and dark themes.
- [ ] On Windows, verify drop before setup, cancellation, validation and reopening MediaInfo after a restart.
- [ ] Verify Ctrl and Shift selection, export of filtered and selected rows, hover values and chart markers with a real sample history on Windows.

## 0.4.2 preview

- [x] Add configurable encoder benchmarks with a generated clip or an open SDR video. Include preset, quality, length and repeat controls.
- [x] Show encoding speed as a real-time multiplier in the main progress display and benchmark results.
- [ ] Verify the benchmark dialog and real-time labels on Windows.

## 0.4.1 preview

- [x] Wrap the encoder inventory to the available width and reclaim the empty diagnostic pane. Allow hiding and restoring reports.
- [ ] Run the Windows reflow check at narrow and wide sizes with the diagnostic pane open and closed.

## 0.4.0 preview

Checked items indicate implemented features. Platform checks remain open until verified on the corresponding systems.

- [x] Add local GPU preset checks and a repeatable basic versus Details benchmark under Encoder details.
- [x] Add an automated Windows layout check to the build workflow. Run it on Windows with --check-layout.
- [x] Exercise software preset lists and endpoint quality settings with two FFmpeg builds and omit confirmed SVT preset aliases.
- [x] Limit the HDR path to static 10-bit BT.2020 PQ or HLG via libx265, with metadata checks before committing output.
- [x] Windows icon visibility confirmed by the user. The EncodeLab icon is visible in the title bar in the supplied screenshot.
- [ ] Revisit matched-quality comparisons as part of the deferred Match quality redesign. Software comparisons are tested.

## 0.3.0 preview

- [x] Grow sample history with the window while keeping the output controls accessible.
- [ ] Verify the table height, column sizing and live footer at different Windows display scales.
- [x] User confirmed no noticeable slowdown with Details enabled in normal use.

## 0.2.0 preview

Checked items are implemented in this build. Windows desktop, external viewer and GPU validation remain open.

- [ ] Verify UI, persistence, cancellation and comparison on Windows 10 and 11.
- [x] User completed a six-test NVIDIA AV1 NVENC batch in EncodeLab 0.6.0. Presets p5, p6 and p7 ran at CQ 36 and 39 on a 15-second, 1440 × 1080, 25 fps sample. Quality analysis completed for all 375 frames of the final sample.
- [x] User ran **Check GPU presets** in 0.6.0. AV1, H.264 and HEVC NVENC and H.264 and HEVC AMF passed. AV1 AMF returned error 30. The QSV probes failed on this system.
- [x] User completed all three HEVC (H.265) AMF sample encodes in EncodeLab 0.6.0 with the quality preset and QP 21, 24 and 27. The 15-second clip started at 122 seconds and contained 375 frames at 1440 × 1080, 25 fps.
- [x] User completed all nine Intel AV1 Quick Sync (`av1_qsv`) tests in EncodeLab 0.6.0 using medium, slow and slower at ICQ 21, 24 and 27. The final sample completed quality analysis for all 375 frames. New samples used a network share.
- [x] User completed hardware encoder testing for NVIDIA NVENC, Intel QSV and AMD AMF. No further manual codec or profile checks are planned.
- [x] User confirmed Video Compare works with SDR video after selecting the executable on Windows.
- [ ] Test Video Compare with HDR video on Windows using the matching FFV1 reference.
- [x] Show basic time-based progress during full and sample encodes. The batch percentage includes encoding and scoring when applicable.

## Source information

- [x] Add an **Open in MediaInfo** button at the right edge of the source information area, just before Quality metrics. Open the current source video. If MediaInfo cannot be found, prompt for MediaInfo.exe and remember its path.
- [x] Show more source details as the window widens. Prioritize file size, video bitrate, bit depth, display and pixel aspect ratios (DAR/SAR), scan type, HDR/SDR and audio codec/channels where available. Keep the basic source summary, button and Quality metrics visible at narrow widths. Reuse cached metadata when resizing.

## Appearance

- [x] Fix the large gap between Speed preset and CRF in the main AV1 settings row. Stretch the preset button to the available column width, align its arrow to the right.
- [x] Create a multi-resolution Windows icon (.ico) for EncodeLab and embed it in EncodeLab.exe.
- [x] Add dark mode with Light, Dark and System options.
  - [x] Remember the selected theme after restart.
  - [ ] Check contrast in the results grid, input controls, progress bar and activity log on Windows 10 and 11.
  - [x] Keep theme labels in the external language files.

## Live progress

- [x] Show elapsed wall-clock time (HH:MM:SS) beside the progress bar during sample and full encodes. For batches, show both the current encode time and total batch time, including quality analysis. Update once per second using a local stopwatch and retain final times after completion or cancellation.
- [x] Display the current frame count, FPS, speed and percentage during both sample and full encodes. Use the existing FFmpeg progress stream and refresh the UI about twice per second. Avoid extra decoding, frame counting passes and disk scans.
  - [x] Use output time divided by the effective clip or video duration. If duration is unknown, show processed time and frames. Show total frames only when reliable metadata is available.
  - [x] Show current test number, total tests and separate overall batch progress. Label encoding and quality measurement as separate stages. Reserve completion for successful finalization.
  - [x] Include estimated time remaining, bitrate and output size when available from the existing progress stream and timer. Skip unavailable values and coalesce updates to avoid blocking FFmpeg.
  - [x] Enable Details by default. Keep display comparison under --benchmark-diagnostics. Default Benchmark to Supported only.

## Sample test

- [x] Add **Import list** to Sample History. Open an earlier EncodeLab installation’s `Settings/history.jsonl` or a saved TXT or CSV export. Make past results available for browsing, filtering and comparison without re-encoding.
  - [x] Preserve available source and sample paths, clip times, encoder, preset, quality settings, scores, size, timing and run information. Show a dash for missing fields such as VMAF P1 and P5 in older versions.
  - [x] Merge into current history, skip duplicates and report imported, skipped and invalid rows. Keep previous history intact and verify that importing the same list twice adds no duplicates.
  - [x] Keep measurements visible when media files are missing. Allow relinking moved sample folders for playback and file browsing.

- [x] Add a **Color scale** toggle to Sample History and remember the preference. Apply an Excel-style continuous red–yellow–green background gradient independently to each numeric results column using the visible rows. Red marks the worst value, yellow the midpoint and green the best.
  - [x] Higher is better for VMAF Mean, P1, P5, SSIM and PSNR. Lower is better for Size (MiB) and Time (s). Recalculate after filtering. Leave missing values and columns with identical values neutral. Keep numbers and selected rows readable in light and dark themes.

- [x] Add Excel-style filters to Sample History column headers. For numeric columns such as VMAF Mean, P1, P5, SSIM, PSNR, Size (MiB) and Time (s), show a two-handle range slider with visible minimum and maximum values. Let users drag either limit independently and update the visible rows live without ticking individual values.
  - [x] Combine filters across columns and with the text search. For example, set VMAF Mean ≥ 95 and Size ≤ 3 MiB. Keep rows meeting both limits, including the boundary values.
  - [x] Mark filtered headers, provide a reset for each filter and a Clear all filters action, and preserve the underlying history.

- [x] In Sample History, single-click the sample name to play the encoded sample in the default Windows media player.
- [x] Single-click the sample path to open its containing folder in File Explorer with the sample selected. Keep Ctrl+click and Shift+click available for multi-selection in both columns.

- [x] Add CSV (.csv) alongside TXT (.txt) in Sample History’s **Save as text** dialog. Export selected rows or all filtered rows in the current sort order with headers and full paths. Use UTF-8 and correctly escape commas, quotes and line breaks. Verify Turkish characters and filenames containing commas in Excel.

- [x] Add **Save as text** to Sample History. Export all rows matching the current filter or only selected rows to a UTF-8 .txt file. Preserve the current sort order and include column headers, tab-separated values and full untruncated paths.

- [x] Allow multiple Sample History rows to be selected with Ctrl+click and Shift+click. Keep the selection when switching to Quality graph. Plot selected should overlay one line per sample for the chosen metric (VMAF, SSIM or PSNR).
  - [x] Use distinct colors and a legend showing the clip, encoder, preset and quality setting. Show all selected scores at the hovered timestamp.
  - [x] Align matching clips by source time. Flag different sources or intervals so users know when the lines represent different footage.

- [x] Fix the square shown beside sorted Sample History headers, as seen on VMAF / MiB. Show an up arrow for ascending order and a down arrow for descending order. Clear the indicator on unsorted columns and reserve enough space for it with automatic or manual column sizing.

- [x] Reopen Sample History column sizing. Add an **Auto-adjust columns** checkbox beside the filter.
  - [x] When enabled, fit headers and visible values with enough padding to clearly separate adjacent columns. Prioritize the source filename, clip, encoder, preset, quality, scores (including VMAF P1 and P5), size and time. Recalculate when results, filters, the metric or window width change.
  - [x] Keep the FFmpeg location column narrow even when extra space is available. Truncate long paths with an ellipsis and show the full path on hover. Cap the sample path width so it cannot crowd out results.
  - [x] When disabled, preserve manually adjusted widths.

- [x] For AV1 encoders, replace the separate Test presets text box with a checkbox next to each supported preset in the existing Speed preset dropdown. Keep the dropdown open while checking multiple presets. Use checked presets for Run batch and keep the active preset clearly marked for Test current and Start encode. Update the test count as selections change.

- [x] Automatically recommend a representative sample when a source opens. Replace the fixed first 15 seconds as the default.
  - [x] Scan short windows across the timeline at low resolution. Deprioritize likely intros, credits, fades, black frames and title cards. Retain static but detailed content such as slides, code and small text.
  - [x] For consistent footage, suggest one 15–30 second clip with typical motion and detail. For varied footage, suggest up to three distinct non-overlapping clips of about 15 seconds each, including typical content and challenging detail or motion.
  - [x] Preview the timestamps, selection rationale and total test workload. Allow manual start, length and clip selection. For very short videos use the available duration. If scanning fails, offer an editable midpoint clip when duration is known.
  - [x] Reuse identical intervals for every CRF and preset combination. Store the intervals and per-clip scores in history and identify the weakest clip in the summary.

- [x] Keep test history across runs and restarts. Append new results and group them by source, sample start, duration and run date. Let users filter and clear history without deleting sample files.
- [x] Add comma-separated speed presets alongside CRF selection. Support testing one CRF across multiple presets or every selected CRF and preset combination on the same clip in one batch.
  - [x] Show the total before starting. CRFs 24, 27 and 30 with SVT-AV1 presets 3, 4 and 5 produce nine results.
  - [x] Save each combination as a separate row with encoder, preset, CRF, scores, size, elapsed time and sample path.
  - [x] Run sequentially by default for comparable timing. Allow optional parallel jobs with a concurrency limit and mark those timings in history.

## Output filenames

- [x] Start all generated filenames with the original source name, removing only the final extension. Append the encoder, speed preset and CRF actually used for each output.
  - [x] Full encode example for Lesson.01.mp4 — Lesson.01_libsvtav1_preset4_crf27.mkv
  - [x] Include the sample start and duration for test clips — Lesson.01_libsvtav1_preset4_crf27_sample_60s_15s.mkv
  - [x] Refresh automatic names when settings change. Preserve manually edited names and never overwrite existing files.

## FFmpeg encoder support

- [x] When a video is dropped without a configured FFmpeg build, open the Select FFmpeg dialog. Keep the dropped path and automatically open the video after validating ffmpeg.exe and ffprobe.exe. If the user cancels, leave the current source unchanged.

- [x] Show discovered encoders, profile options and unconfigured encoders in Encoder details. Read encoder help to refine available speed presets for selected codecs.

- [x] Replace the three-encoder restriction with dynamic video encoder discovery via `ffmpeg -hide_banner -encoders`. Save multiple FFmpeg builds and refresh capabilities when switching builds.
- [x] Expand encoder help parsing to additional codec-specific options and allow advanced custom parameters.
- [x] Hide controls that do not apply to lossless or profile-based encoders.
- [x] Expand software profiles to include libaom-av1, librav1e, VP9, FFV1 and ProRes alongside SVT-AV1, x265 and x264.
- [x] Add NVIDIA NVENC, Intel Quick Sync and AMD AMF profiles for AV1, HEVC and H.264 where available. Run a short test encode to verify hardware and driver readiness. Explain failures in the UI.
- [x] Compare encoders and FFmpeg builds on identical clips at matched measured quality. Report size and elapsed time, starting with SVT-AV1 versus AV1 NVENC at a shared VMAF target.

## Encoding and analysis

- [x] Fix **Match quality → Add candidate** for multiple selected speed presets. Add one candidate per distinct selected preset in a single click, using the chosen encoder, FFmpeg build, options and quality search range. Preserve single-selection behavior and skip duplicates.
  - [x] With presets 2, 3 and 4 checked and CRF values 24, 27 and 30, expect three candidates, each searching 24–30. Click again to confirm the list stays at three. Check the existing ten-candidate limit before adding the group.

- [x] Add a **Quality vs Size** graph using Sample History results for the same source, start time and duration. Plot sample size (MiB) or average bitrate on the horizontal axis and VMAF, SSIM or PSNR on the vertical axis. Use a separate curve for each encoder and preset, with points for the tested CRF or equivalent quality setting. On hover, show the setting, measured quality, size and encoding time. Highlight the smallest result meeting the chosen quality threshold. Mark an estimated knee only when enough measured points support it.

- [x] Replace VMAF/MiB in Sample History with separate sortable **VMAF P1** and **VMAF P5** columns. Keep VMAF Mean and Size (MiB) visible. Preserve metric selection for recommendations.
  - [x] Compute each clip’s 1st and 5th percentile from individual frame scores during the existing VMAF pass. Explain in tooltips that these values are the lower percentile cutoffs, not averages of the worst frames.
  - [x] Store the percentiles in history and include them in text exports. Show a dash for unavailable measurements or older entries without frame data. Test against known scores, including short clips and repeated values.
- [x] Recommend CRF and preset from sample scores, size and time.

- [x] Investigate **Min. score → Recommend** in v0.5.4. A qualifying encode can appear larger than another passing result, and the selection can vary. Show the comparison scope, combined size and lowest clip score so the highlighted row is clear.
  - [x] Test VMAF ≥ 95 with two clips. If A produces 1 + 5 MiB and B produces 2 + 2 MiB and all scores pass, B should win across both clips. If B falls below 95 on either clip, A should win. For a single clip, select the smallest passing sample.
  - [x] Repeat with the same candidates after sorting, changing the selected row within the run and clicking Recommend again. Check filters, multiple runs, missing clips and exact ties. Ensure a stable winner for identical inputs and make any change in scope visible.
- [x] Integrate Video Compare.
- [x] Plot quality scores over time.
- [x] Add static HDR support and metadata checks within the 0.4.0 scope.
- [x] Add a batch queue and saved encoding profiles.
