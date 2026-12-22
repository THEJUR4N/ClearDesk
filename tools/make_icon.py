# Original icon generated from geometric primitives; no external assets.
import struct,zlib,sys,pathlib
kind='clear'
def chunk(t,b):return struct.pack('>I',len(b))+t+b+struct.pack('>I',zlib.crc32(t+b)&0xffffffff)
def png(n):
    pixels=[]
    for y in range(n):
      row=bytearray([0])
      for x in range(n):
        a,b=(x+.5)*64/n,(y+.5)*64/n
        if 4<=a<=60 and 4<=b<=60:
          color=(15,32,49,255) if kind=='clear' else (44,26,60,255)
          if kind=='clear':
            if 13<=a<=48 and ((17<=b<=23) or (31<=b<=37)):color=(62,198,189,255)
            if (19<=a<=29 and abs(b-(a+17))<3.5) or (26<=a<=47 and abs(b-(52-(a-24)*.95))<3.5):color=(230,245,250,255)
          else:
            for xx,top in [(13,30),(27,20),(41,12)]:
              if xx<=a<=xx+9 and top<=b<=48:color=(202,153,245,255)
            if 11<=a<=53 and 49<=b<=52:color=(244,234,250,255)
        else:color=(0,0,0,0)
        row.extend(color)
      pixels.append(row)
    payload=zlib.compress(b''.join(pixels))
    return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',n,n,8,6,0,0,0))+chunk(b'IDAT',payload)+chunk(b'IEND',b'')
def make(path):
    sizes=[16,32,48,64];data=[png(n) for n in sizes];off=6+16*len(sizes)
    header=struct.pack('<HHH',0,1,len(sizes))
    for n,p in zip(sizes,data):
      header+=struct.pack('<BBBBHHII',n,n,0,0,1,32,len(p),off);off+=len(p)
    pathlib.Path(path).write_bytes(header+b''.join(data))
if __name__=='__main__':make(sys.argv[1])
