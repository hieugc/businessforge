import {useState} from 'react';
import {Button} from '../../shared/ui/Button';
import {Modal} from '../../shared/ui/Modal';
import {StatusMessage} from '../../shared/ui/StatusMessage';
import {featureTours} from '../../shared/ui/feature-tour-steps';
import {FlowCanvas} from './FlowCanvas';
import {createEmptyFlowDraft, validateFlowDraft, type FlowDraftState} from './flow-canvas';
import {usePreferences} from '../../shared/preferences/PreferencesProvider';
import './flow-editor.css';

export interface FlowEditorDialogProps {
  readonly projectId: string;
  readonly bearer: string;
  readonly initialDraft: FlowDraftState | null;
  readonly onApply: (draft: FlowDraftState) => boolean;
  readonly onPreview: (draft: FlowDraftState) => void;
  readonly onClose: () => void;
}

export function FlowEditorDialog({projectId,bearer,initialDraft,onApply,onPreview,onClose}:FlowEditorDialogProps) {
  const {locale}=usePreferences();
  const en=locale==='en';
  const [base]=useState(()=>initialDraft??createEmptyFlowDraft());
  const [draft,setDraft]=useState(base);
  const [full,setFull]=useState(false);
  const [confirm,setConfirm]=useState(false);
  const [error,setError]=useState('');
  function requestClose(){
    if(confirm)setConfirm(false);
    else if(draft!==base)setConfirm(true);
    else onClose();
  }
  function apply(preview: boolean){
    const result=validateFlowDraft(draft);
    if(!result.valid){setError(result.diagnostics.map(item=>item.message).join(' '));return;}
    if(preview) onPreview(draft);
    else if(!onApply(draft)){
      setError(en?'This draft cannot be stored in the project revision. Use Start, End and If with a boolean input such as flag == true, or keep a session preview.':
        'Bản nháp này chưa thể lưu vào revision. Dùng Start, End và If với biến boolean như flag == true, hoặc giữ bản xem thử trong phiên.');
      return;
    }
    onClose();
  }
  return <Modal open title={en?'Edit Flow':'Chỉnh sửa Flow'} onClose={requestClose}
    closeLabel={en?'Close':'Đóng'} closeOnBackdrop={false}
    className={full?'bf-flow-dialog bf-flow-dialog--full':'bf-flow-dialog'}
    headerActions={<Button variant="secondary" size="sm" aria-pressed={full}
      label={full?(en?'Restore size':'Thu nhỏ'):(en?'Fullscreen':'Toàn màn hình')}
      onActivate={()=>setFull(value=>!value)} />}
    footer={confirm?<div className="bf-flow-confirm">
      <p role="alert">{en?'Discard draft changes?':'Bỏ thay đổi chưa áp dụng?'}</p>
      <Button variant="secondary" label={en?'Keep editing':'Tiếp tục chỉnh'} onActivate={()=>setConfirm(false)} />
      <Button variant="secondary" label={en?'Discard':'Bỏ thay đổi'} onActivate={onClose} />
    </div>:<>
      <Button variant="secondary" label={en?'Keep session preview':'Giữ bản xem thử trong phiên'} onActivate={()=>apply(true)} />
      <Button label={en?'Apply to draft':'Áp dụng vào bản nháp'} onActivate={()=>apply(false)} />
    </>}>
    <p className="bf-flow-session-note">{en?'Apply updates the project draft. Save revision to keep changes.':'Áp dụng sẽ cập nhật bản nháp Project. Bấm Save revision để lưu thay đổi.'}</p>
    <details><summary>{en?'Feature guide':'Hướng dẫn tính năng'}</summary>
      <ol>{featureTours.flow.map(([id,vi,english])=><li key={id}>{en?english:vi}</li>)}</ol>
    </details>
    <div data-tour="flow-editor">
      <FlowCanvas visual={null} onSelectNode={()=>undefined} projectId={projectId} bearer={bearer} draft={draft} onDraftChange={setDraft} />
    </div>
    <StatusMessage kind="error" message={error} />
  </Modal>;
}
