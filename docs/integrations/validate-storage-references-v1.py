#!/usr/bin/env python3
"""Validate persisted metadata and all pages without printing reference keys."""
import datetime, hashlib, json, pathlib, re, struct, sys, uuid
VERSION = 'storage-references-v1'
COVERAGE = {'student': 'current,fingerprint,acquired,archived,handoff-receipt', 'mistake': 'item,practice,intake,target-object,target-attempt,return,return-object,return-attempt,handoff', 'homework': 'detail,daily-submission,annotation'}
META = {'version','provider','snapshotId','createdAt','expiresAt','coverage','entryCount','pageSize','pageCount','sha256','deletionAuthorized'}
PAGE = {'version','provider','snapshotId','index','keys','isLast'}
def require(condition):
    if not condition: raise ValueError('StorageReferences v1 evidence is incomplete or invalid')
def date(value):
    require(isinstance(value,str))
    parsed=datetime.datetime.fromisoformat(value.replace('Z','+00:00'))
    require(parsed.tzinfo is not None and parsed.utcoffset()==datetime.timedelta(0))
    return parsed
def validate(evidence, live=False):
    require(isinstance(evidence,dict) and set(evidence)=={'metadata','pages'})
    m=evidence['metadata'];pages=evidence['pages']
    require(isinstance(m,dict) and set(m)==META and isinstance(pages,list))
    provider=m['provider']; require(provider in COVERAGE and m['version']==VERSION and m['coverage']==COVERAGE[provider])
    require(isinstance(m['snapshotId'],str) and str(uuid.UUID(m['snapshotId']))==m['snapshotId'] and uuid.UUID(m['snapshotId']).int!=0)
    require(type(m['entryCount']) is int and 0<=m['entryCount']<=100000 and type(m['pageSize']) is int and m['pageSize']==500)
    count=m['entryCount']; expected=max(1,(count+499)//500)
    require(type(m['pageCount']) is int and m['pageCount']==expected and len(pages)==expected and m['deletionAuthorized'] is False)
    created=date(m['createdAt']);expires=date(m['expiresAt']);require(expires-created==datetime.timedelta(minutes=10))
    if live:require(created<=datetime.datetime.now(datetime.timezone.utc)+datetime.timedelta(seconds=5)<expires)
    require(isinstance(m['sha256'],str) and re.fullmatch('[0-9a-f]{64}',m['sha256']) is not None)
    keys=[]
    for index,page in enumerate(pages):
        require(isinstance(page,dict) and set(page)==PAGE)
        require(all(page[k]==m[k] for k in ['version','provider','snapshotId']))
        require(type(page['index']) is int and page['index']==index and type(page['isLast']) is bool and page['isLast']==(index==expected-1))
        require(isinstance(page['keys'],list) and len(page['keys'])==min(500,max(0,count-index*500)))
        require(all(isinstance(key,str) and key for key in page['keys'])); keys.extend(page['keys'])
    require(len(keys)==count and len(set(keys))==count and keys==sorted(keys,key=lambda key:key.encode('utf-8')))
    digest=hashlib.sha256();size=0
    for value in [VERSION,provider,str(count),*keys]:
        raw=value.encode('utf-8'); size+=4+len(raw);require(size<=32*1024*1024)
        digest.update(struct.pack('<i',len(raw)));digest.update(raw)
    require(digest.hexdigest()==m['sha256'])
    return provider,count
if __name__=='__main__':
    try:
        evidence=json.loads(pathlib.Path(sys.argv[1]).read_text()); live='--live' in sys.argv[2:]
        if isinstance(evidence,list):
            results=[validate(item,live) for item in evidence];require(len(results)==3 and {item[0] for item in results}==set(COVERAGE))
        else:results=[validate(evidence,live)]
        print('PASS StorageReferences v1:',', '.join(provider+' '+str(count) for provider,count in results))
    except (ValueError,KeyError,TypeError,UnicodeError,IndexError,OSError):
        print('FAIL StorageReferences v1: incomplete or invalid evidence',file=sys.stderr);sys.exit(1)
