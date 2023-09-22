ffmpeg.exe -i %1 -acodec libmp3lame -b:a 320k %1.320.mp3
ffmpeg.exe -i %1 -acodec libmp3lame -q:a 4 %1.vbr.mp3
