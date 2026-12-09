import React,{useId} from 'react';
import type {Entity,Relationship} from './model-draft';

export function RelationshipGraph({entities,relationships}:{entities:readonly Entity[];relationships:readonly Relationship[]}) {
  const marker=useId();
  const visible=entities.slice(0,24);
  const indexes=new Map(visible.map((entity,index)=>[entity.name,index]));
  const page=relationships.filter(item=>indexes.has(item.from)&&indexes.has(item.to));
  if(!visible.length)return <p className="muted">Chưa có entity để vẽ sơ đồ.</p>;
  // Keep the preview compact and use the regular relationship editor for edits.
  const height=visible.length*58+36;
  const row=(key:string)=>(indexes.get(key)??0)*58+43;
  return <figure style={{margin:'0 0 1rem',overflowX:'auto'}}>
    <figcaption>Relationship graph · {page.length} links{visible.length<entities.length?' · 24 entities shown':''}</figcaption>
    <svg aria-hidden="true" viewBox={'0 0 560 '+height} style={{width:'100%',minWidth:290,maxHeight:520}}>
      <defs><marker id={marker} markerWidth="10" markerHeight="10" refX="8" refY="4" orient="auto" markerUnits="userSpaceOnUse">
        <path d="M0,0 L8,4 L0,8 Z" fill="#3157a7"/>
      </marker></defs>
      {page.map((item,index)=>{
        const from=row(item.from),to=row(item.to);
        const lane=253+index%18*15;
        const edgeY=from===to?to+13:to;
        return <path key={item.name} d={`M228,${from} H${lane} V${edgeY} H228`} fill="none" stroke="#3157a7" strokeOpacity=".7" markerEnd={'url(#'+marker+')'}>
          <title>{item.name}: {item.from} → {item.to} ({item.cardinality})</title>
        </path>;
      })}
      {visible.map(entity=><g key={entity.name}>
        <rect x="8" y={row(entity.name)-22} width="219" height="45" rx="7" fill="#f5f7fb" stroke="#dfe5ee"/>
        <text x="20" y={row(entity.name)+5} fill="#162239" fontFamily="system-ui" fontSize="15">
          <title>{entity.name}</title>{entity.name.length>22?entity.name.slice(0,21)+'…':entity.name}
        </text>
      </g>)}
    </svg>
  </figure>;
}
