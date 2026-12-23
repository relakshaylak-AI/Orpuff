import {createServer} from 'node:http';
import {createHash,createHmac,createPrivateKey,createPublicKey,randomUUID,sign,timingSafeEqual} from 'node:crypto';
import {readFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';

const amount=4500,currency='INR';
const mac=(secret,text)=>createHmac('sha256',secret).update(text).digest('hex');
const equal=(a,b)=>typeof b==='string' && /^[a-f0-9]{64}$/.test(b) &&
  timingSafeEqual(Buffer.from(a,'hex'),Buffer.from(b,'hex'));
const orderOK=id=>/^order_[A-Za-z0-9]+$/.test(id);
export function issue(key,order,payment){
  if(!orderOK(order)||!payment||payment.order_id!==order||payment.status!=='captured'||
     payment.captured!==true||payment.amount!==amount||payment.currency!==currency||
     payment.amount_refunded!==0||!/^pay_[A-Za-z0-9]+$/.test(payment.id)) throw Error('Unpaid');
  const payload='ORPUFF-PRO-INR4500-V1-'+createHash('sha256').update(order).digest('hex');
  return payload+'.'+sign('sha256',Buffer.from(payload),key).toString('base64');
}

export function server({origin,key,id,secret,api}){
  if(!/^rzp_(test|live)_[A-Za-z0-9]+$/.test(id)||!secret||key.asymmetricKeyType!=='rsa'||
    key.asymmetricKeyDetails.modulusLength<2048||key.asymmetricKeyDetails.publicExponent!==65537n||
    !origin.startsWith('https://')||new URL(origin).origin!==origin) throw Error('Invalid merchant configuration');
  const cookieName='__Host-orpuff';
  return createServer(async(req,res)=>{
    res.setHeader('Cache-Control','no-store');
    res.setHeader('X-Content-Type-Options','nosniff');
    res.setHeader('X-Frame-Options','DENY');
    res.setHeader('Referrer-Policy','strict-origin');
    const reply=(status,data,type='text/plain; charset=utf-8')=>{
      res.writeHead(status,{'Content-Type':type});res.end(data);
    };
    try {
      const cookie=(req.headers.cookie||'').split('; ').find(v=>v.startsWith(cookieName+'='))?.split('=')[1]||'';
      const [order,expires,tag]=cookie.split('.');
      const valid=orderOK(order)&&Number(expires)>Date.now()&&equal(mac(secret,'session:'+order+':'+expires),tag);
      if(req.method==='GET'&&req.url==='/')return reply(200,html,'text/html; charset=utf-8');
      if(req.method!=='POST'||req.headers.origin!==origin||req.headers['content-type']!=='application/json')return reply(403,'Denied');
      let raw='';
      for await(const part of req){raw+=part;if(raw.length>4096)return reply(413,'Too large');}
      const body=JSON.parse(raw);
      const json=data=>reply(200,JSON.stringify(data),'application/json');
      if(req.url==='/order'){
        if(valid)return json({id,order});
        const result=await api('/orders',{amount,currency,receipt:randomUUID()});
        if(!orderOK(result.id)||result.amount!==amount||result.currency!==currency)throw Error();
        const end=Date.now()+86400000;
        const token=mac(secret,'session:'+result.id+':'+end);
        res.setHeader('Set-Cookie',cookieName+'='+result.id+'.'+end+'.'+token+'; Secure; HttpOnly; SameSite=Strict; Path=/; Max-Age=86400');
        return json({id,order:result.id});
      }
      if(!valid)return reply(401,'No current order');
      let payment;
      if(req.url==='/confirm'){
        const pid=body.razorpay_payment_id;
        if(typeof pid!=='string'||!/^pay_[A-Za-z0-9]+$/.test(pid)||body.razorpay_order_id!==order||
           !equal(mac(secret,order+'|'+pid),body.razorpay_signature))return reply(403,'Signature rejected');
        payment=await api('/payments/'+pid);
        if(payment.id!==pid)throw Error();
      }else if(req.url==='/recover'){
        const list=await api('/orders/'+order+'/payments');
        payment=list.items.find(p=>p.status==='captured');
        if(!payment&&list.items.some(p=>p.status==='authorized'||p.status==='refunded'))return reply(409,'Check the payment before retrying');
      }else return reply(404,'Unknown route');
      if(!payment||payment.status!=='captured')return reply(202,'Awaiting capture');
      const ticket=issue(key,order,payment);
      res.setHeader('Content-Disposition','attachment; filename="OrpuffPro.orpuff"');
      return reply(200,ticket,'application/octet-stream');
    }catch{reply(502,'Unable to verify the order. Retry from this browser.');}
  });
}
const html=`<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Orpuff Pro</title><style>body{background:#161427;color:white;font:18px system-ui;margin:15vh auto;width:min(88%,500px)}h1{color:#ffca5e}button{padding:14px;border:none;border-radius:12px;font:bold 16px system-ui;margin:6px;background:#ffca5e;cursor:pointer}#retry{background:#ebe5ff}</style>
<h1>Orpuff Pro</h1><p>Unlock the interactive cloud for ₹45 once. No subscription.</p>
<p>Download the license after payment. Choose Orpuff Pro in the tray menu and activate with the file. Save a private backup.</p>
<button id="buy">Pay ₹45 with Razorpay</button><button id="retry">Retrieve license</button>
<p id="status" role="status"></p>
<script src="https://checkout.razorpay.com/v1/checkout.js"></script>
<script>
const msg=document.querySelector('#status'),pay=document.querySelector('#buy');
const post=(path,data={})=>fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(data)});
async function retrieve(data){
 const r=await post(data?'/confirm':'/recover',data);
 if(r.status===202)return false;
 if(r.status!==200)throw Error();
 const a=document.createElement('a');a.href=URL.createObjectURL(await r.blob());a.download='OrpuffPro.orpuff';a.click();
 setTimeout(()=>URL.revokeObjectURL(a.href),30000);
 msg.textContent='License ready. Import OrpuffPro.orpuff in Orpuff.';pay.disabled=true;return true;
}
const pending=()=>msg.textContent='Payment unconfirmed. If charged, do not pay again. Retry Retrieve license in this browser within 24 hours or contact the seller with your receipt.';
document.querySelector('#retry').onclick=async()=>{try{if(!await retrieve())pending()}catch{pending()}};
pay.onclick=async()=>{
 pay.disabled=true;
 try{
 const r=await post('/order');if(!r.ok)throw Error();const info=await r.json();
 if(await retrieve())return;
 new Razorpay({key:info.id,order_id:info.order,amount:4500,currency:'INR',name:'Orpuff Pro',
 description:'Interactive cloud · lifetime access',modal:{ondismiss:()=>{pay.disabled=false}},
 handler:async data=>{try{if(!await retrieve(data))pending()}catch{pending()}}}).open();
 }catch{pending();pay.disabled=false}
};
</script>`;

if(process.argv[1]&&import.meta.url===pathToFileURL(process.argv[1]).href){
 const {ORPUFF_ORIGIN:origin,RAZORPAY_KEY_ID:id,RAZORPAY_KEY_SECRET:secret,ORPUFF_PRIVATE_KEY_FILE:file}=process.env;
 const key=createPrivateKey(readFileSync(file));
 const pub=createPublicKey(key).export({format:'jwk'});
 const api=async(path,body)=>{
   const response=await fetch('https://api.razorpay.com/v1'+path,{method:body?'POST':'GET',
     redirect:'error',signal:AbortSignal.timeout(15000),headers:{Authorization:'Basic '+Buffer.from(id+':'+secret).toString('base64'),
     'Content-Type':'application/json'},body:body?JSON.stringify(body):undefined});
   if(!response.ok)throw Error();return response.json();
 };
 const listener=server({origin,key,id,secret,api});
 console.log('Public build settings\n'+origin+'/\n'+Buffer.from(pub.n,'base64url').toString('base64'));
 listener.listen(8080,'127.0.0.1');
}
