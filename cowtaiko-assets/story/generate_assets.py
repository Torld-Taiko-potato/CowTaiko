from PIL import Image, ImageDraw
import math, os
out=os.path.dirname(os.path.abspath(__file__))
def save(im,name): im.save(os.path.join(out,name)); print(name, im.size)
# map background 1280x720
im=Image.new('RGB',(1280,720),(135,206,235)); d=ImageDraw.Draw(im,'RGBA')
for y in range(720):
    t=y/720; d.line([(0,y),(1280,y)],fill=(int(120+60*t),int(200-40*t),int(235-80*t)))
d.ellipse([1050,40,1180,170],fill=(255,230,120),outline=(255,190,60),width=6)
for cx,cy,s in [(180,110,1),(480,80,.7),(820,130,.85)]:
    for dx,dy,r in [(-60,10,45),(0,-15,60),(65,10,48),(0,18,55)]:
        d.ellipse([cx+dx*s-r*s,cy+dy*s-r*s*.6,cx+dx*s+r*s,cy+dy*s+r*s*.6],fill=(255,255,255,235))
# hills
d.ellipse([-300,430,700,900],fill=(110,190,90))
d.ellipse([500,470,1500,950],fill=(90,175,80))
d.rectangle([0,620,1280,720],fill=(80,160,70))
# path winding
pts=[(90,640),(300,560),(470,600),(640,500),(820,545),(980,450),(1150,490)]
d.line(pts,fill=(240,220,170),width=46,joint='curve')
d.line(pts,fill=(225,200,145),width=34,joint='curve')
# trees
for x,y in [(150,470),(380,430),(720,420),(1050,380),(1200,560),(60,540)]:
    d.rectangle([x-8,y,x+8,y+70],fill=(120,80,45))
    d.ellipse([x-55,y-95,x+55,y+25],fill=(55,140,60),outline=(40,110,45),width=4)
# flowers
import random; random.seed(7)
for _ in range(90):
    x,y=random.randint(10,1270),random.randint(600,710); c=random.choice([(255,120,160),(255,230,90),(255,255,255),(200,140,255)])
    d.ellipse([x-5,y-5,x+5,y+5],fill=c)
save(im,'map_bg.png')
# bad end bg dark
im2=Image.new('RGB',(1280,720),(25,20,40)); d=ImageDraw.Draw(im2,'RGBA')
for y in range(720):
    t=y/720; d.line([(0,y),(1280,y)],fill=(int(20+30*t),int(18+10*t),int(45+20*t)))
d.ellipse([1030,50,1170,190],fill=(230,230,210))
d.ellipse([990,35,1130,175],fill=(35,28,55))
random.seed(3)
for _ in range(160):
    x,y=random.randint(0,1279),random.randint(0,430); d.ellipse([x,y,x+3,y+3],fill=(255,255,255,200))
d.rectangle([0,600,1280,720],fill=(15,25,20))
save(im2,'badend_bg.png')

def cow(name, body, patch, horn=(240,220,180), angry=False, bell=True, scale=1.0):
    W,H=480,420; im=Image.new('RGBA',(W,H),(0,0,0,0)); d=ImageDraw.Draw(im)
    # legs
    for x in (130,190,290,350):
        d.rounded_rectangle([x,300,x+42,395],18,fill=body,outline=(60,45,40),width=5)
        d.rectangle([x,368,x+42,395],fill=(70,55,50))
    # tail
    d.line([(105,210),(60,300)],fill=body,width=16); d.ellipse([38,290,82,345],fill=patch)
    # body
    d.rounded_rectangle([95,150,400,330],80,fill=body,outline=(60,45,40),width=6)
    d.ellipse([150,180,260,270],fill=patch); d.ellipse([300,240,390,320],fill=patch)
    # head
    d.ellipse([300,55,465,230],fill=body,outline=(60,45,40),width=6)
    # ears
    d.ellipse([285,80,350,130],fill=patch,outline=(60,45,40),width=4)
    d.ellipse([425,80,480,130],fill=patch,outline=(60,45,40),width=4)
    # horns
    d.polygon([(325,75),(300,15),(355,55)],fill=horn,outline=(120,95,60))
    d.polygon([(440,75),(465,15),(410,55)],fill=horn,outline=(120,95,60))
    # muzzle
    d.rounded_rectangle([330,150,445,225],35,fill=(255,205,215),outline=(60,45,40),width=5)
    d.ellipse([355,175,378,198],fill=(150,80,95)); d.ellipse([400,175,423,198],fill=(150,80,95))
    # eyes
    if angry:
        d.line([(335,105),(370,122)],fill=(40,30,30),width=8); d.line([(435,105),(400,122)],fill=(40,30,30),width=8)
        d.ellipse([345,122,368,148],fill=(200,40,40)); d.ellipse([405,122,428,148],fill=(200,40,40))
    else:
        d.ellipse([342,108,368,140],fill=(40,35,35)); d.ellipse([404,108,430,140],fill=(40,35,35))
        d.ellipse([350,114,359,124],fill=(255,255,255)); d.ellipse([412,114,421,124],fill=(255,255,255))
    if bell:
        d.rectangle([360,225,415,242],fill=(200,60,60))
        d.ellipse([372,238,405,275],fill=(255,205,60),outline=(160,120,20),width=4)
    save(im,name)
cow('calf.png',(255,250,240),(255,170,190),bell=True)
cow('enemy_cow.png',(120,110,125),(60,55,75),angry=True,bell=False)
cow('enemy_boss.png',(90,70,90),(170,40,60),angry=True,bell=False)
cow('villager_cow.png',(245,235,215),(160,120,85),bell=False)
# dialogue frame 1100x190
im=Image.new('RGBA',(1100,190),(0,0,0,0)); d=ImageDraw.Draw(im)
d.rounded_rectangle([6,6,1094,184],28,fill=(255,252,240,242),outline=(120,80,45),width=8)
d.rounded_rectangle([22,22,1078,168],20,outline=(255,190,90),width=4)
save(im,'dialogue_frame.png')
# hp bar frame/fill 520x54
im=Image.new('RGBA',(520,54),(0,0,0,0)); d=ImageDraw.Draw(im)
d.rounded_rectangle([4,4,516,50],22,fill=(40,35,45,230),outline=(255,255,255),width=5)
save(im,'hp_frame.png')
im=Image.new('RGBA',(500,36),(0,0,0,0)); d=ImageDraw.Draw(im)
d.rounded_rectangle([0,0,500,36],16,fill=(235,70,80))
d.rounded_rectangle([0,0,500,16],8,fill=(255,150,150))
save(im,'hp_fill.png')
# node icons 96
for name,col,sym in [('node_battle',(235,80,80),'x'),('node_talk',(90,170,255),'!'),('node_shop',(255,190,60),'c'),('node_branch',(170,120,255),'?'),('node_goal',(90,205,110),'g'),('node_clear',(160,160,160),'o')]:
    im=Image.new('RGBA',(96,96),(0,0,0,0)); d=ImageDraw.Draw(im)
    d.ellipse([6,6,90,90],fill=col,outline=(255,255,255),width=7)
    d.ellipse([6,6,90,90],outline=(90,70,50),width=3)
    if sym=='x': d.line([(32,32),(64,64)],fill=(255,255,255),width=11); d.line([(64,32),(32,64)],fill=(255,255,255),width=11)
    elif sym=='!': d.rectangle([43,24,53,58],fill=(255,255,255)); d.ellipse([42,64,54,76],fill=(255,255,255))
    elif sym=='c': d.ellipse([28,28,68,68],fill=(255,230,130),outline=(180,130,20),width=5)
    elif sym=='?': d.arc([30,20,66,58],180,360,fill=(255,255,255),width=10); d.line([(48,55),(48,64)],fill=(255,255,255),width=10); d.ellipse([42,68,54,80],fill=(255,255,255))
    elif sym=='g': d.polygon([(48,18),(78,48),(48,78),(18,48)],fill=(255,255,255))
    else: d.ellipse([34,34,62,62],outline=(255,255,255),width=9)
    save(im,name+'.png')
