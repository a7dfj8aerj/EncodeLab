// Read vertically stacked, display-order RGB48 pairs streamed by FFmpeg.
// A PPM header carries the actual post-rotation dimensions without a probe.
use ssimulacra2::{LinearRgb, compute_frame_ssimulacra2};
use std::io::{self, BufRead, BufReader, Write};
use std::process::{Command, Stdio};

type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;

fn score(mut input: impl BufRead) -> Result<()> {
    let lut: Vec<f32> = (0..=65535).map(|v| {
        let t = v as f32 / 65535.0;
        if t <= 0.04045 { t / 12.92 } else { ((t + 0.055) / 1.055).powf(2.4) }
    }).collect();
    let mut buffer = Vec::new();
    let mut out = io::stdout().lock();
    let mut count = 0;
    while !input.fill_buf()?.is_empty() {
        let mut header = String::new();
        input.read_line(&mut header)?;
        input.read_line(&mut header)?;
        input.read_line(&mut header)?;
        let mut fields = header.split_whitespace();
        if fields.next()!=Some("P6") { return Err("Expected binary PPM".into()); }
        let w:usize=fields.next().ok_or("width")?.parse()?;
        let rows:usize=fields.next().ok_or("height")?.parse()?;
        let h=rows/2;
        if fields.next()!=Some("65535") || rows%2!=0 || !(8..=16384).contains(&w)
            || !(8..=16384).contains(&h) || w*h>40_000_000 {
            return Err("Invalid RGB48 frame pair".into());
        }
        buffer.resize(w*h*6,0);
        let mut frame = || -> Result<LinearRgb> {
            input.read_exact(&mut buffer)?;
            let pixels=buffer.chunks_exact(6).map(|p| {
                let channel=|i:usize| lut[u16::from_be_bytes([p[i],p[i+1]]) as usize];
                [channel(0),channel(2),channel(4)]
            }).collect();
            Ok(LinearRgb::new(pixels,w,h)?)
        };
        let value=compute_frame_ssimulacra2(frame()?,frame()?)?;
        if !value.is_finite(){return Err("Non-finite score".into());}
        writeln!(out,"{value}")?;
        count+=1;
    }
    if count==0 {return Err("No frame pairs".into());}
    Ok(())
}

fn main() -> Result<()> {
    let mut args=std::env::args_os().skip(1);
    let mut cmd=Command::new(args.next().ok_or("Missing FFmpeg")?);
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        cmd.creation_flags(0x08000000);
    }
    let mut ff=cmd.args(args).stdin(Stdio::null()).stdout(Stdio::piped()).spawn()?;
    let result=score(BufReader::new(ff.stdout.take().unwrap()));
    if result.is_err(){let _=ff.kill();}
    let status=ff.wait()?;
    result?;
    if !status.success(){return Err("FFmpeg failed".into());}
    Ok(())
}
