import { Badge } from '../Badge';
import { Modal } from '../Modal';
import type { ShellProject, StudioSection } from './StudioNavigation';

export interface ObjectTraceabilityDrawerProps {
  open: boolean;
  onClose: () => void;
  isVi: boolean;
  workspaceId: string;
  role: string;
  section: StudioSection;
  project?: ShellProject;
  dirty?: boolean;
  lastJobId?: string;
}

/**
 * Displays live workspace, project, draft status, and last generation job traceability metadata.
 */
export function ObjectTraceabilityDrawer({
  open,
  onClose,
  isVi,
  workspaceId,
  role,
  section,
  project,
  dirty,
  lastJobId,
}: ObjectTraceabilityDrawerProps) {
  return (
    <Modal open={open} title={isVi ? 'Truy vết ngữ cảnh Studio' : 'Studio Context Traceability'} onClose={onClose}>
      <dl className="bf-trace-list">
        <div>
          <dt>{isVi ? 'Workspace ID' : 'Workspace ID'}</dt>
          <dd><code>{workspaceId}</code></dd>
        </div>
        <div>
          <dt>{isVi ? 'Vai trò hiện tại' : 'Current Role'}</dt>
          <dd><Badge tone="info">{role}</Badge></dd>
        </div>
        <div>
          <dt>{isVi ? 'Màn hình đang mở' : 'Active Section'}</dt>
          <dd><code>{section}</code></dd>
        </div>
        {project && (
          <div>
            <dt>{isVi ? 'Project đang chọn' : 'Selected Project'}</dt>
            <dd>
              <strong>{project.name || project.id}</strong> (<code>{project.id}</code>)
            </dd>
          </div>
        )}
        <div>
          <dt>{isVi ? 'Trạng thái bản nháp' : 'Draft Status'}</dt>
          <dd>
            <Badge tone={dirty ? 'warning' : 'success'}>
              {dirty ? (isVi ? 'Chưa lưu' : 'Unsaved changes') : (isVi ? 'Đã đồng bộ' : 'Saved')}
            </Badge>
          </dd>
        </div>
        {lastJobId && (
          <div>
            <dt>{isVi ? 'Generation Job gần nhất' : 'Latest Generation Job'}</dt>
            <dd><code>{lastJobId}</code></dd>
          </div>
        )}
      </dl>
    </Modal>
  );
}
