import {useEffect, useId, useRef, useState} from 'react';
import {featureTours} from '../../shared/ui/feature-tour-steps';
import {FlowCanvas} from './FlowCanvas';
import {createEmptyFlowDraft, validateFlowDraft, type FlowDraftState} from './flow-canvas';
import {usePreferences} from '../../shared/preferences/PreferencesProvider';

export interface FlowEditorDialogProps {
  readonly projectId: string;
  readonly bearer: string;
  readonly initialDraft: FlowDraftState | null;
  readonly onApply: (draft: FlowDraftState) => void;
  readonly onClose: () => void;
}

export function FlowEditorDialog({projectId,bearer,initialDraft,onApply,onClose}:FlowEditorDialogProps) {
  const dialog=useRef<HTMLDialogElement>(null);
  const heading=useId();
  const {locale}=usePreferences();
  const en=locale==='en';
  const [base]=useState(()=>initialDraft??createEmptyFlowDraft());
  const [draft,setDraft]=useState(base);
  const [full,setFull]=useState(false);
  const [confirm,setConfirm]=useState(false);
  const [error,setError]=useState('');
  useEffect(()=>{
    const element=dialog.current;
    const previous=document.activeElement instanceof HTMLElement?document.activeElement:null;
    element?.showModal();
    return ()=>{element?.close();previous?.focus();};
  },[]);
  function requestClose(){
    if(draft!==base)setConfirm(true);
    else onClose();
  }
  function apply(){
    const result=validateFlowDraft(draft);
    if(!result.valid){setError(result.diagnostics.map(item=>item.message).join(' '));return;}
    onApply(draft);
    onClose();
  }
  return <dialog ref={dialog} aria-labelledby={heading} className={full?'bf-flow-dialog bf-flow-dialog--full':'bf-flow-dialog'}
    onCancel={event=>{event.preventDefault();if(confirm)setConfirm(false);else requestClose();}}>
    <header className="bf-flow-dialog__header">
      <div><h2 id={heading}>{en?'Edit Flow':'Chỉnh sửa Flow'}</h2>
        <p>{en?'Changes apply to this editing session, not to a saved revision.':'Thay đổi áp dụng cho phiên chỉnh sửa này, chưa được lưu vào revision.'}</p></div>
      <div className="bf-flow-toolbar__group">
        <button type="button" onClick={()=>setFull(value=>!value)} aria-pressed={full}>{full?(en?'Restore size':'Thu nhỏ'):(en?'Fullscreen':'Toàn màn hình')}</button>
        <button type="button" onClick={requestClose}>{en?'Close':'Đóng'}</button>
      </div>
    </header>
    <details><summary>{en?'Feature guide':'Hướng dẫn tính năng'}</summary>
      <ol>{featureTours.flow.map(([id,vi,english])=><li key={id}>{en?english:vi}</li>)}</ol>
    </details>
    <div data-tour="flow-editor">
      <FlowCanvas visual={null} onSelectNode={()=>undefined} projectId={projectId} bearer={bearer} draft={draft} onDraftChange={setDraft} />
    </div>
    {error&&<p role="alert">{error}</p>}
    {confirm?<div role="alert">
      <p>{en?'Discard unsaved changes?':'Bỏ thay đổi chưa áp dụng?'}</p>
      <button type="button" onClick={()=>setConfirm(false)}>{en?'Keep editing':'Tiếp tục chỉnh'}</button>
      <button type="button" onClick={onClose}>{en?'Discard':'Bỏ thay đổi'}</button>
    </div>:<button type="button" onClick={apply}>{en?'Apply to draft':'Áp dụng vào bản nháp'}</button>}
  </dialog>;
}
