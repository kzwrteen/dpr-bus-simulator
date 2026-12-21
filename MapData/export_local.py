"""OSM ways -> local UTM centerlines, simple footprints and named areas."""
import argparse, collections, functools, json, math, re, sys, xml.etree.ElementTree as ET
p=argparse.ArgumentParser(); p.add_argument('osm',nargs='+'); p.add_argument('--bbox',nargs=4,type=float,default=(38.385,48.327,38.440,48.353)); a=p.parse_args(); b=tuple(a.bbox)
O=(38.399910,48.339684); A=6378137.; F=1/298.257223563; E=F*(2-F); EP=E/(1-E); K=.9996
@functools.lru_cache(maxsize=60000)
def utm(q):
 l,p=map(math.radians,q); c=math.cos(p); t=math.tan(p)**2; C=EP*c*c; d=(l-math.radians(39))*c; N=A/math.sqrt(1-E*math.sin(p)**2)
 M=A*((1-E/4-3*E**2/64-5*E**3/256)*p-(3*E/8+3*E**2/32+45*E**3/1024)*math.sin(2*p)+(15*E**2/256+45*E**3/1024)*math.sin(4*p)-(35*E**3/3072)*math.sin(6*p))
 return 5e5+K*N*(d+(1-t+C)*d**3/6+(5-18*t+t*t+72*C-58*EP)*d**5/120), K*(M+N*math.tan(p)*(d*d/2+(5-t+9*C+4*C*C)*d**4/24+(61-58*t+t*t+600*C-330*EP)*d**6/720))
x0,z0=utm(O)
def pt(q):
 x,z=utm(q); return {'x':round(x-x0,3),'z':round(z-z0,3)}
def inside(q): return b[0]<=q[0]<=b[2] and b[1]<=q[1]<=b[3]
def clip(a,c):
 x,y=a; dx=c[0]-x; dy=c[1]-y; u=0.; v=1.
 for p,q in ((-dx,x-b[0]),(dx,b[2]-x),(-dy,y-b[1]),(dy,b[3]-y)):
  if abs(p)<1e-14:
   if q<0: return None
  elif p<0: u=max(u,q/p)
  else: v=min(v,q/p)
  if u>=v: return None
 return a if u==0 else (x+u*dx,y+u*dy),c if v==1 else (x+v*dx,y+v*dy)
def paths(q):
 part=[]
 for a,c in zip(q,q[1:]):
  if a==c: continue
  cc=clip(a,c)
  if cc is None:
   if part: yield part; part=[]
   continue
  s,e=cc
  if part and part[-1]!=s: yield part; part=[]
  if not part: part=[s]
  if e!=part[-1]: part.append(e)
 if part: yield part
def metric(v):
 m=re.fullmatch(r'\s*(\d+(?:[.,]\d+)?)\s*m?\s*',v or ''); return float(m[1].replace(',','.')) if m else 0.
def integer(v): return int(v) if re.fullmatch(r'[0-9]{1,3}',v or '') else 0
nodes={}; ways={}; diag=collections.Counter(); classes=collections.Counter(); bounds=[]
for src in a.osm:
 os=ET.parse(src).getroot()
 if os.tag!='osm' or os.find('bounds') is None: sys.exit('Expected OSM map XML with bounds: '+src)
 bounds.append({k:float(v) for k,v in os.find('bounds').attrib.items()})
 nodes.update({n.get('id'):(float(n.get('lon')),float(n.get('lat'))) for n in os.findall('node')}); diag['relationsNotProcessed']+=len(os.findall('relation'))
 for w in os.findall('way'):
  wid=w.get('id')
  if wid not in ways or int(w.get('version','0'))>=int(ways[wid].get('version','0')): ways[wid]=w
out={'schema':'dprbus-osm-local-v1','attribution':'© OpenStreetMap contributors','license':'https://www.openstreetmap.org/copyright','odbl':'https://opendatacommons.org/licenses/odbl/1-0/','sourceBbox':dict(zip(('west','south','east','north'),b)),'rawSourceBounds':bounds,'origin':{'latitude':O[1],'longitude':O[0],'crs':'EPSG:32637','eastingM':round(x0,3),'northingM':round(z0,3)},'roads':[],'buildings':[],'areas':[]}
for wid,w in sorted(ways.items(),key=lambda x:int(x[0])):
 t={a.get('k'):a.get('v') for a in w.findall('tag')}; h=t.get('highway'); building=t.get('building'); area=wid in {'200984996','192936072','242860426','709024130'} or t.get('leisure') in {'park','garden','playground'}
 if not (h or building or area): continue
 refs=[r.get('ref') for r in w.findall('nd')]
 if len(refs)<2 or any(r not in nodes for r in refs): diag['waysWithMissingNodes']+=1; continue
 q=[nodes[r] for r in refs]; name=t.get('name:ru') or t.get('name') or t.get('name:uk') or ''
 if h and t.get('area')!='yes' and h not in {'construction','proposed'}:
  for i,part in enumerate(paths(q)):
   pp=[]
   for v in map(pt,part):
    if not pp or pp[-1]!=v: pp.append(v)
   if len(pp)<2: continue
   row={'id':wid,'part':i,'name':name,'highway':h,'widthM':metric(t.get('width')),'lanes':integer(t.get('lanes')),'oneway':{'yes':1,'true':1,'1':1,'-1':-1}.get(t.get('oneway'),0),'access':t.get('access',''),'motorVehicle':t.get('motor_vehicle',''),'surface':t.get('surface',''),'bridge':t.get('bridge',''),'tunnel':t.get('tunnel',''),'layer':t.get('layer',''),'clipped':part!=q,'points':pp}
   out['roads'].append(row); classes[h]+=1
   if row['clipped']: diag['clippedRoadParts']+=1
   if row['widthM']>0: diag['roadsWithWidthTagParsed']+=1
 if building or area:
  if refs[0]!=refs[-1] or len(set(refs))<3: diag['openPolygonsSkipped']+=1; continue
  if not all(map(inside,q)): diag['edgeOrOutsidePolygonsSkipped']+=1; continue
  pp=list(map(pt,q))
  if abs(sum(s['x']*e['z']-e['x']*s['z'] for s,e in zip(pp,pp[1:])))<.01: diag['degeneratePolygonsSkipped']+=1; continue
  if building and building!='no': out['buildings'].append({'id':wid,'kind':building,'levels':integer(t.get('building:levels')),'heightM':metric(t.get('height')),'points':pp})
  if area: out['areas'].append({'id':wid,'name':name,'kind':t.get('landuse') or t.get('leisure') or '', 'points':pp})
out['audit']={'roadClasses':dict(classes),'roads':len(out['roads']),'buildings':len(out['buildings']),'areas':len(out['areas']),**dict(diag)}
json.dump(out,sys.stdout,ensure_ascii=False,separators=(',',':'),allow_nan=False)
