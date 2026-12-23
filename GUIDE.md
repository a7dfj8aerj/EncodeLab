# EncodeLab user guide

## Help and shortcuts

Press F1 for the current tab or focused setting. Close help with Escape. Use ? to read the offline guide or visit the installed release.
See the [FFmpeg.party SVT-AV1 guide](https://ffmpeg.party/guides/av1/) for third-party recommendations on presets and quality. The ? menu also links to it. Download ETA appears after several speed measurements.

Use **Export data** in Quality graph to save the displayed series as CSV or JSON. Hidden series and unchecked points are excluded. X uses the plotted time in seconds, MiB or kbps. Timeline frame numbering starts at one. Zooming preserves the full series for export.

Hardware marks are from [Simple Icons 13.21.0](https://github.com/simple-icons/simple-icons/tree/13.21.0). Trademarks belong to their owners.


## SSIMULACRA2

Open an SDR source and select **Quality metrics** → **SSIMULACRA2**. Keep encodelab-ssim2.exe beside EncodeLab.exe. Both Windows packages include it. The app remembers each metric switch. Leave SSIMULACRA2 off to save CPU time and memory, especially with parallel 4K jobs.

Run **Test current** or **Test batch**. Higher scores indicate a closer match. Scores can be negative. Set a separate target from VMAF. Mean averages the frames, while P5 and P1 show the fifth and first percentiles. A dash means no measurement. Filter or export these columns like other numeric results.

Right-click selected samples and plot **SSIMULACRA2** to inspect dips. Keep frame cache files with the samples to reuse them after restart. Choosing SSIMULACRA2 in **Match quality** requests that measurement even when it is off for normal samples. HDR scoring skips this metric.

## Profiles and options

Save the current encoder, preset and quality under a descriptive name. Load a profile to reuse it. Advanced options depend on the FFmpeg build.

## Queue

Choose a unique output file per job. Check video and audio options before running the queue.

## Match quality

For a single clip, enter one sample start time. Choose one preset and a batch quality range such as 20, 35. Click **Add candidate**, set VMAF to 95 and click **Find quality**. The app encodes trial clips and reports the closest tested setting that reaches 95. Add a second candidate to switch to **Compare**.

## Activity log

Review FFmpeg commands and errors. Remove private paths before sharing reports.

## Audio

Select a track, choose Copy original, Encode or No audio, then select the next track. Each track starts in copy mode when opening a source. Settings apply to Test current, Test batch and full encodes. Copy can retain a fraction of an audio packet at a cut. Choose Encode for finer boundaries.

## New in 0.8.2

Details starts enabled. Benchmark uses the same hardware checks as the main encoder selector. Clear Supported only in the benchmark dialog to see all profiles. Launch EncodeLab.exe --benchmark-diagnostics to expose Basic vs Details for developer testing.

## New in 0.8.0

- Use **Download tools** to choose a Windows x64 ZIP. EncodeLab looks up the latest full FFmpeg build from GyanD/codexffmpeg and Video Compare from pixop/video-compare. MediaInfo CLI 26.10 comes from MediaArea. Review the URL and size before downloading. The app checks SHA-256 against the GitHub asset digest when available or the pinned MediaInfo digest. Each extraction uses a new directory.
- Drop a trusted ffmpeg.exe, MediaInfo.exe or video-compare.exe to configure it. Keep ffprobe.exe beside FFmpeg. EncodeLab checks the application folder, Tools and the selected FFmpeg folder for missing programs.
- **Supported only** starts checked. Uncheck it before applying a saved profile for an encoder omitted by the device scan.
- Use the Video encoder and Preset header filters alongside Clip. Columns can reveal the FFmpeg location, version and command. The command records the temporary filename used before the final rename. Exports include these fields and may contain private paths.
- The graph legend shows the lowest cached score for the selected metric, its one-based sample frame and time. A dash indicates unavailable frame data. Use **Show legend** to reclaim the space. Zoom in before dragging the slider.
- Windows uses per-monitor DPI scaling. Moving the window between displays refreshes the plot and automatic column measurements.

## New in 0.7.0

- **Audio** stores separate codec, bitrate, quality, sample rate and channel choices per track. Queued jobs retain a snapshot. Benchmark and Match quality experiments remain video-only.
- **Supported only** filters the video dropdown using a short hardware encode. Encoder details shows results. Use Rescan after hardware changes, or Check GPU presets for individual modes.
- **Import list** accepts EncodeLab JSONL, CSV and tab-separated TXT. Exported text contains rounded scores and less metadata than JSONL. Use the Clip column filter to isolate intervals.
- When moving between computers, select a local or trusted shared FFmpeg build. To reconnect files, select a history row, choose Relink folder, select the old parent and browse to its replacement. The mapping applies to its subfolders on this PC. Avoid simultaneous edits to shared history.


## First comparison

1. Select your trusted ffmpeg.exe. Place ffprobe.exe beside it. Both are external tools. FFmpeg builds with libvmaf enable VMAF, and SSIM and PSNR are available with the corresponding filters. Open a progressive SDR video and review the proposed sample timestamps.
2. Select **libsvtav1** and open **Speed preset**. Choose the active preset in the left column with the round buttons. Check multiple batch presets on the right without closing the menu. Select **Done**. For example, choose 4 as active, check 3, 4 and 5, and enter 24, 27 and 30 in the batch quality field. This creates nine encodes per clip. If a build explicitly maps SVT presets 12 or 13 to another speed, EncodeLab hides those aliases during discovery.
3. **Test current** uses the active preset and top quality field on all listed clips. **Test batch** uses the checked presets and the lower quality list. **Start encode** applies the active settings to the entire source. All encoders with multiple presets use the same checkboxes. FFV1 and ProRes hide settings that do not apply.
4. Choose one job for comparable timings. Up to four concurrent jobs can share the machine. Limit each batch to 120 clip encodes. Samples are kept in a new directory beside the output. A custom output name stays fixed until you click **Auto name** or change sources.
5. Select a history row, choose the metric and enter a minimum in the metric's original units, such as 95 for VMAF. **Recommend** selects the weakest clip of the smallest complete setting that meets the minimum on every clip of that run. Ties favor faster encodes. Click **Apply selected** to copy the settings. Check the source and active FFmpeg build before encoding.

## Filter and compare samples

- Use the funnel in a numeric header to drag the lower and upper limits. For example, raise VMAF Mean to 95 and lower Size to 3 MiB. Both limits are inclusive. Active filters combine with search. Reset a single column from its funnel or click × beside the search field to clear all filters.
- Enable **Color scale** to compare the visible results. Green marks high quality, short encoding times and small files. Yellow marks the midpoint and red the opposite end. Each column uses its own range. Missing, nonfinite and constant values stay neutral.
- Click **Sample name** to play the encoded MKV in the default player or **Sample path** to select it in Explorer. Ctrl and Shift preserve multi-selection.
- **Save as text** offers tab-separated TXT and comma-separated CSV with UTF-8 encoding. Choose the selected rows or the full filtered list. Exports include hidden columns and full paths.
- **Recommend** uses visible rows from the selected run, source and builds. By default, every planned interval must be present and pass the minimum. The result shows the smallest combined size, the lowest score and the run ID. **This clip** restricts the comparison to the selected interval. Equal sizes favor shorter total encoding time, then a fixed profile order.
- In **Match quality**, select multiple batch presets and click **Add candidate** once. Each preset gets the same quality range. The app skips duplicates and checks the ten-candidate limit before adding the group. With a single preset, the active speed controls the candidate.

## Table columns

In Sample history or the benchmark report, click **Columns…**. Uncheck columns to hide them, enter widths and click **Apply**. **Reset all** restores all columns and the default sizing for that table. Dragging a header divider or entering a width switches to manual sizing. Each table remembers its own layout. Full text exports and copied reports include hidden columns.

## Benchmark results

Select Standard, High motion, Fine detail, Film grain, Animation, Screen content, Dark scene, Camera movement or Mixed complexity. Mixed distributes frames across all eight scenes. Preview pattern plays a scaled 12 fps loop. The screen pattern simulates scrolling grid lines. Fine detail requires the zoneplate filter.

Warm-up defaults to enabled. Disable it to include the first run. The requested number of timed repeats stays the same.

- Open **Encoder details → Benchmark…** and run a test. The report adds one row per completed timed run. Click a column header to sort by run, display, time, FPS, real-time speed or size. Click again to reverse the order.
- The highlighted summary stays above the table when you scroll. Each metric has its own median. Basic vs Details shows separate medians and the percentage change in median elapsed time relative to Basic. Positive means Details took longer. The warm-up is excluded.
- **Copy report** copies the current sort order as tab-separated text with settings, the full FFmpeg path and available summaries. Use Ctrl+C on selected rows for just those rows. The full report includes local paths. Check them before sharing.
- On narrow screens, the report fills the pane. Uncheck **Show report** for the full encoder list. Check it again to restore the results. A new test replaces the report. A cancelled test retains finished rows without a final median.

## Live quality analysis

- At **Measuring quality…**, Frames starts again at zero. The denominator comes from the completed sample encode. The number advances as the FFmpeg scoring pass reports processed frames. The display refreshes every half second. Very short analyses may finish before the first refresh.
- **Elapsed** continues from the start of the sample job. **Analysis time** measures the current quality pass. Sample history **Time (s)** still measures encoding alone. The batch timer includes both stages.
- During scoring, **×** shows the average equivalent seconds of video analyzed per second of wall time. It uses frame progress and clip duration, so the internal 25 Hz metric comparison timeline cannot skew the multiplier on 30 or 60 fps footage. This is an approximation for variable frame rates. A dash appears until enough data arrives. Match quality and on-demand frame graphs also report scoring progress.
- For a scored sample the batch bar allocates half its progress to encoding and half to measuring quality. The split represents stages of work. Their actual durations can differ. Encode-only jobs retain their full progress range.

## MediaInfo

Open a video, then click **Open in MediaInfo**. Both the GUI and the command-line edition can be named MediaInfo.exe. Select your trusted executable once. You can reuse the path saved by version 0.5.0.

- The GUI edition opens its own viewer.
- With the command-line edition, EncodeLab displays a separate report window. Choose **Save as text** to save the report in UTF-8 as VideoName.txt. Closing a pending report cancels the request.
- To switch editions, right-click **Open in MediaInfo** and choose **Select MediaInfo.exe**. Shift+click also opens the file picker. Cancelling keeps the previous choice.

## Comparing samples

Select multiple history rows using Ctrl or Shift and right-click to plot them. The VMAF hover list ranks visible curves by the nearest frame score, highest first. Missing scores come last. Legend order remains unchanged.

- Drop a video onto the window. On first use, select ffmpeg.exe with ffprobe.exe beside it. After validation EncodeLab opens the dropped video. Cancelling leaves the current source unchanged.
- Widen the window for additional source metadata where available. **Open in MediaInfo** opens the current source using your selected MediaInfo edition. If needed, choose your trusted MediaInfo.exe once. EncodeLab remembers the location.
- In **Sample history**, use Ctrl+click to select individual rows or Shift+click for a range. **Save as text** exports the selected rows or all rows matching the filter in the displayed sort order, with headers and full paths. TXT uses tabs and CSV uses commas. Check the paths before sharing it.
- Use **Auto-adjust columns** to fit headers and visible results. FFmpeg paths stay compact. Drag a divider to switch to manual sizing. The app remembers manual widths.
- VMAF Mean, P1 and P5 replace the previous quality-to-size ratio. VMAF requires an FFmpeg build with libvmaf. New tests calculate both percentiles during scoring. Existing history still loads and shows a dash for missing values. Run a new sample to populate them.
- P1 and P5 are lower cutoffs at the first and fifth percentiles of sorted frame scores. A P5 of 86 means roughly 5% of frames scored 86 or less. Ties and short clips affect this interpretation. The average of those low frames can be lower. Use the timeline to inspect where the dips occur.
- Try Mean 95, P5 90 or P1 85 as starting thresholds. Choose one metric at a time and check the actual picture. The right target depends on the footage and viewing conditions.

## Encoder details

The encoder inventory now wraps across the full available width. A GPU check opens a diagnostic report beside the list. A benchmark shows its table alongside the list when space allows. Uncheck **Show report** for a full-width list and check it again to restore the results. Selecting another FFmpeg build clears the previous report.

## Tools

### Profiles & options

Enter a name, then select **Save as** to store the active encoder, preset, quality, batch selections and advanced options. Loading requires a compatible selected build. Changing the encoder clears its advanced options. Profiles do not store the source or destination.

The options field takes semicolon-separated key=value pairs. Examples include `g=250; tune=film` for libx264 and `pix_fmt=yuv420p10le; g=161` for compatible libsvtav1 builds. Review the accepted options displayed below the field. Only selected video options and selected native codec keys are supported. Encoder help refines ranges where available. Driver, codec and input constraints can still cause errors. Check the Activity log.

### Queue

Choose **Add to queue** for each unique output. **Parallel jobs** defaults to one. Up to four jobs run with separate progress lines. A failure stops new starts. Cancel removes partial files and retains unfinished jobs. Only load trusted settings and FFmpeg paths.

Successful full encodes appear in Sample history with total file size. Measurement is optional after the queue drains. To measure later, select FFmpeg and right-click a full encode. Keep the original and output in place. Full-length analysis can take significant time and disk space.

### Match quality

1. Select an encoder, active preset and FFmpeg build. Use the lower quality field to bound the search, for example 20, 35. Select **Add candidate** in Match quality.
2. Optionally repeat with a different encoder, preset or build. For an RTX 5080, try libsvtav1 preset 4 and av1_nvenc preset p5 if both are available. Each candidate holds its own settings and build.
3. Select the desired scoring build last. All candidates use that build for measurement, the same open source and the same displayed clips. Select the metric, enter the absolute minimum and click **Find quality** for one candidate or **Compare** for multiple candidates. For VMAF the scoring build needs libvmaf.
4. The app searches integer quality levels between the lowest and highest batch values. It assumes increasing quality-control numbers reduce scores, which can have exceptions. It reports the closest tested setting at or above the floor on every clip. If no tested setting qualifies, expand the range toward higher quality. A result outside the displayed tolerance is explicitly flagged. Compare minimum, average, combined sample size and combined encode time. Search and scoring times are excluded. Trials remain in sample history. Up to 10 candidates and 12 clips are supported. Disk use can be substantial.

### Quality graph

In **Sample history**, select the rows to compare. Open **Quality graph**, choose a mode and metric, then click **Plot selected**.

- **Quality over time** overlays VMAF, SSIM, PSNR or SSIMULACRA2 for selected samples. Move the pointer across the plot to see each score in the legend. Matching clips use source timestamps. Different sources or intervals trigger a warning and use time relative to each clip start. New samples save frame scores and times beside each MKV in .el-*.dat files. Keep these files with the sample. If the chosen curve is missing or stale, confirm a one-time measurement. Zoom around the pointer with the wheel, drag or use the slider to pan, and use Reset view to return to the full range. Toggle samples in the legend without rescoring.
- **Quality vs Size** uses stored results. Select one row to include all filtered results for that source path, start and duration. Select several rows from the same clip to compare just those rows. Each curve groups matching encoder, preset, options and builds. Hover over a point to inspect its setting, score, size and encoding time. Missing and nonfinite scores are omitted.
- **Quality vs Bitrate** uses the same results with estimated kilobits per second calculated from sample bytes and clip duration. New Test batch and Test current results count video payload bytes. Older history retains the original container sizes.
- The gold ring marks the smallest sample meeting the chosen floor on this clip. **Recommend** checks every planned clip by default. A gold diamond estimates where increasing file size gives diminishing quality gains. This requires at least four distinct quality settings with increasing size and quality and a clear bend. Try CRF 21, 24, 27, 30 and 33 on a single preset. A straight or sparse curve can have no marker.

### HDR

The supported path is 10-bit 4:2:0 BT.2020 non-constant-luminance PQ or HLG through **libx265**. Leave advanced options empty. Source and temporary output undergo stream checks and an initial 24-packet frame inspection. EncodeLab checks transfer, primaries, matrix, range, pixel format, dimensions and detected mastering display and content light values before renaming the output. If those checks fail, the temporary output is discarded. Hover over the source name to see the tags.

The inspection covers initial packets only. Keep the source. Hover over quality metrics for detected Dolby Vision profile, level, compatibility ID, base layer, enhancement layer and RPU flags. The presence of an enhancement layer alone cannot distinguish MEL from FEL.

- **Copy video** remuxes the full video without re-encoding. The initial metadata must agree with the source.
- **HDR10 base layer** is experimental. It requires verified HEVC Profile 7 with compatibility ID 6, base layer, enhancement layer, RPU, mastering data and limited-range BT.2020 PQ. The native HEVC decoder supplies the base picture. Confirm loss of Dolby Vision and the enhancement layer before processing. A separate enhancement video stream is outside this workflow.
- **HDR to SDR** uses zscale and Mobius tone mapping to limited-range BT.709 for supported static HDR sources. Cross-domain scoring is disabled.
- For supported HDR comparisons, SSIM and PSNR use native code values. **TM VMAF** uses identical tone mapping on both inputs and requires libvmaf, zscale and tonemap. This measures an SDR rendering. No native HDR perceptual score is claimed.
- Profile 7 to 8.1 remains research. [dovi_tool mode 2](https://github.com/quietvoid/dovi_tool) converts RPU metadata and removes FEL mapping. A future workflow must verify one RPU per output frame, identical picture order and output signaling. It cannot restore discarded FEL detail.

### Diagnostics

**Encoder details → Check GPU presets** tries short synthetic jobs on detected NVENC, QSV and AMF encoders. It tests each speed and the quality endpoints at the default speed, stopping each codec at its first error. Check the log for driver messages.

### Configurable benchmark

Open **Encoder details → Benchmark…**. Select an encoder available in the active FFmpeg build, then choose its speed preset and quality. **Use current settings** imports the active encoding settings, including advanced options, when an SDR source is open. Changes in the benchmark dialog leave the main encode settings intact.

- **Test pattern** uses a temporary generated clip, from 360p to 2160p at 24, 25, 30, 50 or 60 fps. Creating the input requires FFmpeg's testsrc2 source and libx264, FFV1 or MPEG-4. Preparation time is excluded. Higher resolutions, frame rates and long clips can use considerable temporary storage.
- **Open video clip** appears when you have an SDR file open. Choose the start and length in whole seconds. The benchmark uses the original resolution and frame timing and encodes only video.
- Set the length to 1–60 seconds and choose 1–10 repeats. **Encoding speed** performs an optional excluded warm-up and one timed encode per repeat. **Basic vs Details** performs an optional warm-up followed by paired runs for each repeat, reversing order between pairs. The original Details setting is restored afterward.
- The report shows elapsed seconds, frames per second, real-time factor, output size and medians. The factor equals media duration divided by elapsed time. A 12-second clip encoded in 6 seconds is 2.00×. For source clips the first output duration is read with FFprobe when available. Timings include FFmpeg startup, decoding and writing the temporary output. Keep source, duration, resolution and frame rate identical when comparing encoders. Results also appear in the activity log. Temporary media are removed after the run.

## Progress and history

- Sample history, Activity log and Encoder details grow with the available window height. The toolbar and output controls stay in place. On short displays scroll the middle area to reach the table. Drag a header divider to resize a column. Hover over a shortened filename or path to see it in full.
- During an encode, the footer shows actual FFmpeg output frames and elapsed time. For full encodes a total is shown only when ffprobe provides a positive video stream frame count. Samples show the current count. Unknown durations show processed media time. No extra frame-counting pass is used.
- The footer displays the current FFmpeg speed multiplier when available. It can differ from the end-to-end benchmark factor, particularly on short jobs. Check **Details** during encoding to display available FPS, estimated time left for this encode, bitrate and current output size. Estimates can fluctuate. FFmpeg may report zero or omit fields until it produces output. A 500 ms UI timer reads the latest complete record per job. Scoring reads FFmpeg progress from the same process that calculates the metrics. No additional video pass is required.
- The batch clock includes scoring. The per-job clock continues until scoring ends. Each active job has a separate line. The last job and batch elapsed times remain after completion or cancellation until the next operation.

**Video Compare** opens a matching temporary FFV1 reference alongside the selected sample. EncodeLab opens video-only samples directly. For samples with other streams, it copies just the video into a temporary file without re-encoding. Your saved sample keeps its audio. Regenerate older samples if a frame is missing at the end. Choose your trusted video-compare.exe when prompted. This needs FFV1 support and sufficient temporary space. Close the viewer to return to EncodeLab.

## Interpreting results

- A quick scan checks up to seven short windows using low-resolution brightness, edge detail and frame differences. It favors typical content and may add challenging motion or detail. It avoids likely black or featureless scenes, but cannot recognize every intro, credit sequence or title card. Short sources use the available footage or a midpoint clip. Unknown durations require manual timing.
- Compare scores on the same footage using a consistent scoring build. Check size after deciding what quality you need. The recommendation uses the selected absolute quality threshold, total size and elapsed time.
- Scoring uses FFmpeg SSIM, PSNR and optional libvmaf. The default VMAF model is used. A dash means no score. Source scoring is limited to yuv420p / yuv420p10le SDR. ProRes scoring is disabled. Matching by decoded frame order assumes aligned progressive footage. Inspect VFR, interlaced, color-converted or anamorphic sources carefully. Sample quality cannot guarantee full-file quality.
- The full MKV uses the first regular video stream, audio as configured in the Audio tab, subtitles, chapters and attachments where supported. Incompatible streams can cause failure. See the HDR restrictions above. Keep your originals.
- NVENC, Intel QSV and AMD AMF profiles depend on FFmpeg, hardware and drivers. A brief synthetic check runs before a hardware job. Source-specific restrictions can still cause a failure. Unsupported encoders are listed separately. Some option ranges are conservative and build-specific.
- Sample history is local in Settings/history.jsonl. Preferences and path mappings are stored under %LOCALAPPDATA%/EncodeLab per computer and installation. Filtering accepts space-separated keywords. Clear history removes all records after confirmation, leaving video files intact. Files in EncodeLab-* directories beside the output are retained for inspection. Existing media files are never replaced.
- The log, settings and history can contain private paths. Redact them before sharing. To add a language copy Languages/en-US.json, edit locale, language and translated string values, then restart. Missing translations fall back to embedded English. The theme selector supports System, Light and Dark.

## Build and tests

Use the .NET 10 SDK in the source folder. To include the scorer, install stable Rust with the MSVC toolchain and Visual Studio C++ build tools.

    dotnet publish Desktop -c Release -r win-x64 --self-contained true -o dist
    cargo build --manifest-path Metrics/Cargo.toml --release --locked
    Copy-Item Metrics/target/release/encodelab-ssim2.exe,Metrics/NOTICES.txt dist
    dotnet run --project Tests -- ffmpeg ffprobe

To test report capture, append --mediainfo followed by the full path to the MediaInfo CLI executable. For PE detection append --gui-image followed by the path to the published EncodeLab.exe.

Use --live-score with a libvmaf build to exercise live scoring on a generated 15-second clip. The integration check expects at least two intermediate feedback records and requires a sufficiently long processing time.

For range probes, append --ranges after ffprobe. Tests require a recent FFmpeg with lavfi, libx264, 10-bit libx265, SSIM and PSNR. They use generated test frames and silent audio. They exercise each detected software profile. The GitHub Actions workflow builds on Windows and checks that the main window opens and closes, then runs --check-layout to exercise themes, resizing and preset controls.

## Windows acceptance checklist

- In the benchmark report, check narrow and wide views at different DPI settings. Sort numeric columns and copy a report into a spreadsheet. Compare Basic and Details, hide and restore the report, cancel a test and switch to GPU diagnostics.

- Run a scored 15-second test, then try two simultaneous jobs. Verify independent measurement counters, advancing elapsed time, the speed multiplier, cancellation and the encode-only time saved to history.

- Test dropping a file before FFmpeg setup, cancellation, invalid tools and successful selection. Open the source in MediaInfo and verify the saved path after restart.
- Check narrow and maximized windows at different display scales. Inspect the source line, SVT-AV1 menu, sorting arrows, long paths and width persistence.
- Compare several rows on the timeline, then select one interval and plot size and bitrate. Check mixed-clip warnings, threshold markers and both text export options.

- Start on Windows 10 and 11, switch all three themes and check text contrast, progress, grid, log and dialogs. Reopen to check settings and history.
- Try a small SDR file with one sample first. Compare two presets and two quality values. Verify recommendation, cancellation, names and manual overrides. Open Video Compare and check the matching segment.
- Use --benchmark-diagnostics for optional display overhead tests. Details is enabled by default.

### Checking HDR comparisons and Dolby Vision copies

Video Compare uses a lossless 10-bit FFV1 reference for supported PQ and HLG clips. For a compatible Profile 7 base-layer comparison, the temporary reference contains only the HDR base layer. The viewer and display determine how the image is rendered.

After copying a Dolby Vision video stream, right-click its full encode row in Sample history and choose **Check Dolby Vision frame alignment**. Keep both files accessible. FFprobe decodes both video streams, so a full movie can take time. You can cancel the check. A pass means each decoded frame has RPU metadata, the frame counts agree and timestamps relative to the first frame agree within 1.1 ms. Check Activity log for mismatch details. Use an FFprobe build that reports Dolby Vision RPU side data. The check cannot detect a different RPU payload attached to the same timestamp.

Converting Profile 7 to 8.1 can discard enhancement-layer picture information, especially with FEL. Keep the original for archival use. EncodeLab does not perform this conversion automatically.
