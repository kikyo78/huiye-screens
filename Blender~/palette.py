# python palette.py <palette.js> <out palette.bytes>      64 x 64 x 64 table: screen colour -> nearest of the web version's 139 colours (OKLab, same weights)
import sys, re, numpy as np
P=np.array(re.search(r'\[(.*?)\]',open(sys.argv[1],encoding='utf8').read(),re.S)[1].split(','),float).reshape(-1,3); n=64; g=(np.arange(n)+.5)/n; b_,g_,r_=np.meshgrid(g,g,g,indexing='ij'); s=np.stack([r_,g_,b_],-1).reshape(-1,3); c=np.where(s<=.04045,s/12.92,((s+.055)/1.055)**2.4)
M1=np.array([[.4122214708,.5363325363,.0514459929],[.2119034982,.6806995451,.1073969566],[.0883024619,.2817188376,.6299787005]]); M2=np.array([[.2104542553,.793617785,-.0040720468],[1.9779984951,-2.428592205,.4505937099],[.0259040371,.7827717662,-.808675766]])
L=np.cbrt(c@M1.T)@M2.T; w=np.array([1,1.8,1.8]); k=np.concatenate([((q[:,None]-P)*w).__pow__(2).sum(2).argmin(1) for q in np.array_split(L,64)]); o=np.clip((P@np.linalg.inv(M2).T)**3@np.linalg.inv(M1).T,0,1); o=np.where(o<=.0031308,o*12.92,1.055*o**(1/2.4)-.055)
np.concatenate([np.rint(o[k]*255),np.full((n**3,1),255)],1).astype(np.uint8).tofile(sys.argv[2]); print(len(P),'colours, used',len(np.unique(k)))
