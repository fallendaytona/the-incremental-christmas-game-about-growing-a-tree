import sys, xml.etree.ElementTree as E
r=E.parse(sys.argv[1]).getroot(); print('total',r.get('total'),'passed',r.get('passed'),'failed',r.get('failed'))
for c in r.iter('test-case'):
    if c.get('result')=='Failed': print('FAILED',c.get('name'),'|',(c.findtext('failure/message') or '').strip()[:300])
    if c.find('output') is not None: print(c.get('name'),'|',c.findtext('output').strip()[:200])
