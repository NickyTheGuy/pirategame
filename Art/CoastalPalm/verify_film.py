import bpy, pathlib, numpy as np
root=pathlib.Path(__file__).resolve().parent
movie=bpy.data.movieclips.load(str(root/'TradeWinds.mp4'))
print('Video',movie.size[:],movie.frame_duration,movie.fps)
assert movie.size[:]==(1920,1080) and movie.frame_duration==450 and abs(movie.fps-30)<.01
def still(i,k):
    image=bpy.data.images.load(str(root.parents[1]/'Builds'/f'Wind{i}-{k}.png'))
    pixels=np.empty(1920*1080*4,np.float32)
    image.pixels.foreach_get(pixels)
    return pixels.reshape(1080,1920,4)[:,:,:3]
for i in range(3):
    a=still(i,0)
    for k in (38,86):
        diff=np.abs(a-still(i,k)).mean(2)
        print('Shot',i,k,'changed pixels',np.sum(diff>.05),'canopy',np.sum(diff[500:]>.05),'ground',np.sum(diff[:300]>.02))
        assert np.sum(diff[500:]>.05)>1000
