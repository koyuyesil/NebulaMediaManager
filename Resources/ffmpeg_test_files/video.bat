::ffmpeg.exe -i %1 -vcodec libx264 -acodec aac "%~dpn1.mp4"
ffmpeg.exe -i %1 -c:v libx264 -c:a ac3 "%~dpn1-encoded.mp4"
