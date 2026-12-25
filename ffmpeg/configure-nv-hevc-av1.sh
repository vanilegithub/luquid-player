#!/bin/sh
# Конфигурация FFmpeg 9.1 (минимальный набор + ВСЕ парсеры из --list-parsers)
# Парсеры включены полностью; остальные компоненты — только нужные для проекта.
PKG_CONFIG_PATH=/home/claude/mingw-prefix/lib/pkgconfig ./configure --extra-cflags=-I/home/claude/mingw-prefix/include --extra-ldflags=-L/home/claude/mingw-prefix/lib \
  --arch=x86_64 --target-os=mingw32 \
  --cross-prefix=x86_64-w64-mingw32- --enable-cross-compile \
  --enable-static --disable-shared \
  --disable-everything --disable-doc --disable-debug --disable-avdevice \
  --enable-small \
  --enable-ffmpeg --enable-ffprobe --disable-ffplay \
  --enable-gpl --enable-libx264 --enable-nvenc --enable-encoder=libx264,h264_nvenc,hevc_nvenc,av1_nvenc,aac --enable-schannel --enable-libdav1d --enable-nvdec --enable-cuvid --enable-ffnvcodec --pkg-config=pkg-config --pkg-config-flags=--static \
  --enable-protocol=file,pipe,http,https,tcp,tls_schannel,crypto \
  --enable-demuxer=mov,flv,matroska,hls,mpegts,aac,h264,hevc,ivf \
  --enable-muxer=mp4,webm,hls,mpegts,matroska,null,rawvideo,pcm_s16le,pcm_f32le \
  --enable-encoder=rawvideo,s16le,f32le,wrapped_avframe \
  --enable-decoder=h264,hevc,vp6,vp6f,vp6a,vp8,vp9,aac,aac_latm,av1,libdav1d,av1_cuvid,hevc_cuvid \
  --enable-parser=aac --enable-parser=dvdsub --enable-parser=mpegaudio --enable-parser=aac_latm --enable-parser=evc --enable-parser=mpegvideo --enable-parser=ac3 --enable-parser=ffv1 --enable-parser=opus --enable-parser=adx --enable-parser=flac --enable-parser=png --enable-parser=ahx --enable-parser=ftr --enable-parser=pnm --enable-parser=amr --enable-parser=g723_1 --enable-parser=prores --enable-parser=apv --enable-parser=g729 --enable-parser=prores_raw --enable-parser=av1 --enable-parser=gif --enable-parser=qoi --enable-parser=avs2 --enable-parser=gsm --enable-parser=rv34 --enable-parser=avs3 --enable-parser=h261 --enable-parser=rw2 --enable-parser=bmp --enable-parser=h263 --enable-parser=sbc --enable-parser=cavsvideo --enable-parser=h264 --enable-parser=sipr --enable-parser=cook --enable-parser=hdr --enable-parser=tak --enable-parser=cri --enable-parser=hevc --enable-parser=vc1 --enable-parser=dca --enable-parser=ipu --enable-parser=vorbis --enable-parser=dirac --enable-parser=jpeg2000 --enable-parser=vp3 --enable-parser=dnxhd --enable-parser=jpegxl --enable-parser=vp8 --enable-parser=dnxuc --enable-parser=jpegxs --enable-parser=vp9 --enable-parser=dolby_e --enable-parser=lcevc --enable-parser=vvc --enable-parser=dpx --enable-parser=misc4 --enable-parser=webp --enable-parser=dvaudio --enable-parser=mjpeg --enable-parser=xbm --enable-parser=dvbsub --enable-parser=mlp --enable-parser=xma --enable-parser=dvd_nav --enable-parser=mpeg4video --enable-parser=xwd  \
  --enable-bsf=aac_adtstoasc \
  --enable-filter=null,anull,scale,format,aresample,aformat \
  --disable-autodetect
