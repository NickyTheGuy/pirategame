import bpy,os
s=bpy.context.scene
s.render.resolution_x=1280
s.render.resolution_y=720
s.render.resolution_percentage=100
s.render.fps=24
s.view_settings.view_transform="Standard"
seq=s.sequence_editor_create().strips
path=os.path.abspath("Art/ShoreGrass/ShorePreview.mp4")
first=seq.new_movie("Low",path,1,1)
first.frame_final_end=73
nextshot=seq.new_movie("Walking",path,2,-23)
nextshot.frame_offset_start=96
assert nextshot.frame_final_start==73 and nextshot.frame_final_end==265
s.frame_start=1;s.frame_end=264
s.render.image_settings.file_format='FFMPEG'
s.render.ffmpeg.format='MPEG4'
s.render.ffmpeg.codec='H264'
s.render.ffmpeg.constant_rate_factor='PERC_LOSSLESS'
s.render.filepath=os.path.abspath("Art/ShoreGrass/BeachGrass.mp4")
bpy.ops.render.render(animation=True)
