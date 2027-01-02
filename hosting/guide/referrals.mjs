// Query aggregate Vercel edge counts. No referrer URLs, cookies or visitor IDs.
import {execFileSync} from 'node:child_process'
import {pages} from './pages.mjs'
import {es,pt} from './translations.mjs'

const hosts=['chatgpt.com','chat.openai.com','www.perplexity.ai','perplexity.ai','gemini.google.com',
  'copilot.microsoft.com','claude.ai','grok.com','you.com','www.meta.ai']
const paths=['/',...Object.keys(pages).map(k=>'/'+k),...Object.keys(es).map(k=>'/es/'+k),...Object.keys(pt).map(k=>'/pt-br/'+k)]
const any=(field,list)=>'('+list.map(value=>field+" eq '"+value+"'").join(' or ')+')'
const filter=["request_hostname eq 'yanix.app'",'http_status eq 200',any('request_path',paths),any('referrer_hostname',hosts)].join(' and ')
const result=JSON.parse(execFileSync('vercel',['metrics','vercel.request.count','--project','yanix-browser','--prod',
  '--filter',filter,'--group-by','referrer_hostname','--group-by','request_path','--since',process.argv[2]||'1d',
  '--limit','100','--format','json'],{encoding:'utf8'}))
console.log(result.query.startTime,'–',result.query.endTime)
console.log('Requests from known assistant hosts. Direct visits and hidden referrers cannot be attributed.')
if(result.summary.length)console.table(result.summary)
else console.log('No matching requests.')
