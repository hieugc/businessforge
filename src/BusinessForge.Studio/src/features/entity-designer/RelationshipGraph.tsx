import {useId,useRef,useState} from 'react';
import type {KeyboardEvent,PointerEvent} from 'react';
import type {Entity,Relationship} from './model-draft';

interface RelationshipGraphProps {
  entities:readonly Entity[];
  relationships:readonly Relationship[];
  onConnect?:(from:string,to:string)=>void;
}

export function RelationshipGraph({entities,relationships,onConnect}:RelationshipGraphProps) {
  const marker=useId();
  const [selectedFrom,setSelectedFrom]=useState<string|null>(null);
  const drag=useRef<{from:string;x:number;y:number}|null>(null);
  const suppressClick=useRef(false);
  const visible=entities.slice(0,24);
  const indexes=new Map(visible.map((entity,index)=>[entity.name,index]));
  const page=relationships.filter(item=>indexes.has(item.from)&&indexes.has(item.to));
  if(!visible.length)return <p className="muted">Chưa có entity để vẽ sơ đồ.</p>;
  // Connections only prime the existing form; its typed command still validates the FK and writes the draft.
  const height=visible.length*58+36;
  const row=(key:string)=>(indexes.get(key)??0)*58+43;
  function complete(from:string,to:string) {
    if(!onConnect||from===to||!indexes.has(from)||!indexes.has(to))return;
    setSelectedFrom(null);
    onConnect(from,to);
  }
  function selectNode(entity:string) {
    if(!onConnect)return;
    if(selectedFrom&&indexes.has(selectedFrom)&&selectedFrom!==entity)complete(selectedFrom,entity);
    else setSelectedFrom(selectedFrom===entity?null:entity);
  }
  function onNodeKey(event:KeyboardEvent<SVGGElement>,entity:string) {
    if(event.key==='Escape'){setSelectedFrom(null);return;}
    if(event.key!=='Enter'&&event.key!==' ')return;
    event.preventDefault();
    selectNode(entity);
  }
  function startDrag(event:PointerEvent<SVGGElement>,from:string) {
    if(!onConnect||event.button!==0||!event.isPrimary)return;
    suppressClick.current=false;
    drag.current={from,x:event.clientX,y:event.clientY};
    event.currentTarget.setPointerCapture(event.pointerId);
  }
  function finishDrag(event:PointerEvent<SVGSVGElement>) {
    const start=drag.current;
    drag.current=null;
    if(!start||!onConnect||Math.hypot(event.clientX-start.x,event.clientY-start.y)<6)return;
    suppressClick.current=true;
    // Pointer capture keeps the event reliable; hit-test to find the release target.
    const hit=event.currentTarget.ownerDocument.elementFromPoint(event.clientX,event.clientY);
    const node=hit?.closest('[data-relationship-node]');
    const to=event.currentTarget.contains(node??null)?node?.getAttribute('data-relationship-node'):null;
    if(to)complete(start.from,to);
  }
  return <figure style={{margin:'0 0 1rem',overflowX:'auto'}}>
    <figcaption>Relationship graph · {page.length} links{visible.length<entities.length?' · 24 entities shown':''}</figcaption>
    {onConnect&&<p className="muted">
      Kéo giữa hai entity hoặc chọn lần lượt bằng Enter.
      {selectedFrom&&<span role="status"> Đã chọn nguồn {selectedFrom}. Chọn entity đích.</span>}
    </p>}
    <svg aria-hidden={onConnect?undefined:true} role={onConnect?'group':undefined}
      aria-label={onConnect?'Nối quan hệ giữa các entity':undefined}
      onPointerUp={finishDrag} onPointerCancel={()=>{drag.current=null;}}
      viewBox={'0 0 560 '+height} style={{width:'100%',minWidth:290,maxHeight:520}}>
      <defs><marker id={marker} markerWidth="10" markerHeight="10" refX="8" refY="4" orient="auto" markerUnits="userSpaceOnUse">
        <path d="M0,0 L8,4 L0,8 Z" fill="var(--bf-color-focus)"/>
      </marker></defs>
      {page.map((item,index)=>{
        const from=row(item.from),to=row(item.to);
        const lane=253+index%18*15;
        const edgeY=from===to?to+13:to;
        return <path key={item.name} d={`M228,${from} H${lane} V${edgeY} H228`} fill="none" stroke="var(--bf-color-focus)" strokeOpacity=".7" markerEnd={'url(#'+marker+')'}>
          <title>{item.name}: {item.from} → {item.to} ({item.cardinality})</title>
        </path>;
      })}
      {visible.map(entity=><g key={entity.name} data-relationship-node={entity.name}
        role={onConnect?'button':undefined} tabIndex={onConnect?0:undefined}
        aria-label={onConnect?'Nối từ '+entity.name:undefined}
        aria-pressed={onConnect?selectedFrom===entity.name:undefined}
        onKeyDown={onConnect?event=>onNodeKey(event,entity.name):undefined}
        onPointerDown={onConnect?event=>startDrag(event,entity.name):undefined}
        onClick={onConnect?()=>{if(!suppressClick.current)selectNode(entity.name);}:undefined}
        style={onConnect?{cursor:'crosshair',touchAction:'none'}:undefined}>
        <rect x="8" y={row(entity.name)-22} width="219" height="45" rx="7" fill="var(--bf-color-bg)"
          stroke={selectedFrom===entity.name?'var(--bf-color-focus)':'var(--bf-color-border)'}/>
        <text x="20" y={row(entity.name)+5} fill="var(--bf-color-text)" fontFamily="system-ui" fontSize="15">
          <title>{entity.name}</title>{entity.name.length>22?entity.name.slice(0,21)+'…':entity.name}
        </text>
      </g>)}
    </svg>
  </figure>;
}
