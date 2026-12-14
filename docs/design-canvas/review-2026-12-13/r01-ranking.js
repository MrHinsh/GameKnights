function wireR01(S) {
  const list=S.querySelector('#ranked-list'); if(!list)return ()=>{};
  const closed=!!S.querySelector('[data-voting-closed]');
  let saved=[...list.children].map(x=>x.querySelector('strong').textContent), dragged=null, keyboardMode=false;
  const listeners=[], timers=new Map();
  const on=(type,fn)=>{S.addEventListener(type,fn);listeners.push([type,fn])};
  function refresh(){
    const rows=[...list.children];
    rows.forEach((row,i)=>{row.querySelector('[data-r01="up"]').disabled=closed||i===0;row.querySelector('[data-r01="down"]').disabled=closed||i===rows.length-1;row.querySelector('[data-r01="remove"]').disabled=closed;row.draggable=!closed});
    S.querySelector('#rank-empty').hidden=rows.length>0;
    S.querySelectorAll('[data-r01="pick"]').forEach(b=>{const i=rows.findIndex(r=>r.querySelector('strong').textContent===b.dataset.game);b.textContent=i<0?'Pick':`Rank ${i+1}`;b.setAttribute('aria-pressed',i>=0)});
    S.querySelector('#rank-summary').textContent=rows.length?rows.map((r,i)=>`${i+1}. ${r.querySelector('strong').textContent}`).join(' · '):'No ranked picks';
  }
  function row(name){const li=document.createElement('li');li.innerHTML='<strong></strong><div class="review-actions"><button type="button" data-r01="up">↑</button><button type="button" data-r01="down">↓</button><button type="button" data-r01="remove">Remove</button></div>';li.querySelector('strong').textContent=name;for(const b of li.querySelectorAll('button'))b.setAttribute('aria-label',`${b.dataset.r01==='remove'?'Remove':b.dataset.r01==='up'?'Move up':'Move down'} ${name}`);return li}
  function changed(){refresh();S.querySelector('#rank-status').textContent='Unsaved changes';}
  on('click',e=>{const b=e.target.closest('[data-r01]');if(!b)return;
    if(b.dataset.r01==='save'){saved=[...list.children].map(x=>x.querySelector('strong').textContent);S.querySelector('#rank-status').textContent='Picks saved · design preview';return}
    if(b.dataset.r01==='cancel'){list.replaceChildren(...saved.map(row));refresh();S.querySelector('#rank-status').textContent='Changes cancelled';return}
    if(closed)return;
    const x=b.closest('li');switch(b.dataset.r01){case 'up':if(x.previousElementSibling)list.insertBefore(x,x.previousElementSibling);break;case 'down':if(x.nextElementSibling)list.insertBefore(x.nextElementSibling,x);break;case 'remove':x.remove();break;case 'pick':if(![...list.children].some(r=>r.querySelector('strong').textContent===b.dataset.game)){if(list.children.length>=Number(list.dataset.limit||3)){S.querySelector('#rank-status').textContent='Pick limit reached. Remove one to choose another.';return}list.append(row(b.dataset.game))}break;}changed();
  });
  on('dragstart',e=>{dragged=e.target.closest('#ranked-list li');if(dragged)e.dataTransfer.setData('text/plain',dragged.querySelector('strong').textContent)});
  on('dragover',e=>{if(dragged&&e.target.closest('#ranked-list li'))e.preventDefault()});
  on('drop',e=>{const target=e.target.closest('#ranked-list li');if(dragged&&target&&target!==dragged){e.preventDefault();const rows=[...list.children];list.insertBefore(dragged,rows.indexOf(dragged)<rows.indexOf(target)?target.nextSibling:target);changed()}dragged=null});
  on('dragend',()=>dragged=null);
  function cancelClose(menu){clearTimeout(timers.get(menu));timers.delete(menu)}
  function later(menu){cancelClose(menu);timers.set(menu,setTimeout(()=>{if(!menu.matches(':hover')&&!keyboardMode)menu.open=false},400))}
  on('pointerdown',()=>keyboardMode=false);
  on('keydown',()=>keyboardMode=true);
  on('pointerout',e=>{const m=e.target.closest('.r01-multiselect');if(m&&e.pointerType==='mouse'&&!m.contains(e.relatedTarget)){keyboardMode=false;later(m)}});
  on('pointerover',e=>{const m=e.target.closest('.r01-multiselect');if(m)cancelClose(m)});
  on('focusout',e=>{const m=e.target.closest('.r01-multiselect');if(m&&!m.contains(e.relatedTarget)){cancelClose(m);m.open=false}});
  on('click',e=>S.querySelectorAll('.r01-multiselect[open]').forEach(m=>{if(!m.contains(e.target))m.open=false}));
  on('keydown',e=>{if(e.key==='Escape'){const m=e.target.closest('.r01-multiselect');if(m){m.open=false;m.querySelector('summary').focus();e.preventDefault()}}});
  on('change',e=>{const m=e.target.closest('.r01-multiselect');if(m){const values=[...m.querySelectorAll('input:checked')].map(x=>x.value);m.querySelector('summary').textContent='Game type · '+(values.join(', ')||'Any');S.querySelectorAll('.review-game').forEach(g=>g.hidden=values.length>0&&!values.includes('Strategy'))}});
  refresh();return ()=>{listeners.forEach(([t,f])=>S.removeEventListener(t,f));timers.forEach(clearTimeout)};
}
if(typeof document!=='undefined'&&document.querySelector('#ranked-list'))wireR01(document);
