import {server,issue} from './server.mjs';
import {generateKeyPairSync,createHmac} from 'node:crypto';
import {writeFileSync} from 'node:fs';
import assert from 'node:assert/strict';
import {once} from 'node:events';
const {privateKey:key,publicKey}=generateKeyPairSync('rsa',{modulusLength:2048});
const order='order_Mock1',origin='https://example.invalid',secret='mock';
const payment={id:'pay_Mock1',order_id:order,status:'captured',captured:true,amount:4500,currency:'INR',amount_refunded:0};
for(const change of [{amount:45},{currency:'USD'},{order_id:'order_Other'},{status:'authorized'},{captured:false},{amount_refunded:1}]){
 assert.throws(()=>issue(key,order,{...payment,...change}));
}
let captured=false,orders=0;
const api=async(path,body)=>{
 if(path==='/orders'){assert.equal(body.amount,4500);assert.equal(body.currency,'INR');orders++;return {...body,id:order};}
 if(path==='/orders/'+order+'/payments')return {items:captured?[payment]:[]};
 assert.equal(path,'/payments/'+payment.id);
 return captured?payment:{...payment,status:'authorized',captured:false};
};
const app=server({origin,secret,key,id:'rzp_test_Mock',api});
app.listen(0,'127.0.0.1');
await once(app,'listening');
try{
 const base='http://127.0.0.1:'+app.address().port;
 let cookie='';
 const post=(route,data={})=>fetch(base+'/'+route,{method:'POST',headers:{origin,cookie,'Content-Type':'application/json'},body:JSON.stringify(data)});
 const page=await (await fetch(base)).text();
 new Function(page.split('<script>')[1].split('</script>')[0]);
 assert.equal((await post('recover')).status,401);
 const response=await post('order',{amount:1});
 cookie=response.headers.get('set-cookie').split(';')[0];
 assert.equal((await response.json()).order,order);
 await post('order');assert.equal(orders,1);
 const info={razorpay_order_id:order,razorpay_payment_id:payment.id,
 razorpay_signature:createHmac('sha256',secret).update(order+'|'+payment.id).digest('hex')};
 assert.equal((await post('confirm',{...info,razorpay_signature:'0'.repeat(64)})).status,403);
 assert.equal((await post('confirm',info)).status,202);
 assert.equal((await post('recover')).status,202);
 captured=true;
 const ticket=await (await post('confirm',info)).text();
 assert.equal(ticket,issue(key,order,payment));
 assert.equal(await (await post('recover')).text(),ticket);
 cookie+='0';assert.equal((await post('recover')).status,401);
 if(process.argv[2])writeFileSync(process.argv[2],Buffer.from(publicKey.export({format:'jwk'}).n,'base64url').toString('base64')+'\n'+ticket);
 console.log('PASS simulated Razorpay order, payment, signature, amount, currency, capture, refund, session, license recovery');
}finally{app.close()}
