# EncodeLab

EncodeLab is a portable Windows app for comparing FFmpeg video settings. Test short clips, compare quality, size and encoding time, then apply your preferred settings to the full video.

[Download for Windows x64](https://github.com/a7dfj8aerj/EncodeLab/releases) · [User guide](https://github.com/a7dfj8aerj/EncodeLab/blob/main/GUIDE.md) · [Version history and to-do list](EncodeLab-TODO.md)

## Get started

Choose a Windows 10 or 11 package from the release assets.

- **Full** (`win-x64.zip`) includes the .NET runtime. Choose this if you’re unsure.
- **Lite** (`win-x64-lite.zip`) has the same features and requires [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).

1. Extract the ZIP to a writable folder and run **EncodeLab.exe**.
2. Choose **Download tools**, drop a trusted `ffmpeg.exe`, or browse with **Select FFmpeg**. Keep `ffprobe.exe` in the same folder. For VMAF, use an FFmpeg build with `libvmaf`.
3. Drop a video into the window and review the suggested sample times.

## Compare settings

For a first test, try a progressive SDR video with **libsvtav1**. Under **Speed preset**, check **3** and **4**. Enter **24, 27, 30** in the batch quality field and click **Run batch**. This tests six combinations per clip.

In **Sample history**, select a result, choose **VMAF** and try a minimum score of **95**. Click **Recommend** to find the smallest combined output that meets the threshold on every sampled clip. The highlighted row shows the weakest clip for those settings.

Click the sample name to review the picture. Choose **Apply selected** and check the output path. **Audio** copies all tracks by default. Choose **Encode** to change audio settings or **No audio** to omit them, then click **Start encode**.

## Upgrading

Close EncodeLab and copy the old `Settings` folder into the new installation before first launch. Alternatively, open **Sample history → Import list** and select the older history.jsonl. For moved samples, select a row and use **Relink folder**.

[Build and test instructions](https://github.com/a7dfj8aerj/EncodeLab/blob/main/GUIDE.md#build-and-tests) · [Verification results](Verification.md)
