import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Icon } from '../../shared/ui/Icon';
import { Panel } from '../../shared/ui/Panel';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import type { StudioSection } from '../../shared/ui/AppShell';

export interface ProductJourneyPanelProps {
  projectCount: number;
  selectedProjectName?: string;
  hasRevision?: boolean;
  hasJob?: boolean;
  hasRelease?: boolean;
  canCreate: boolean;
  onCreateProject?: () => void;
  onNavigate: (section: StudioSection) => void;
  onOpenGuide: () => void;
  onStartTour: () => void;
}

export function ProductJourneyPanel({
  projectCount,
  selectedProjectName,
  hasRevision = false,
  hasJob = false,
  hasRelease = false,
  canCreate,
  onCreateProject,
  onNavigate,
  onOpenGuide,
  onStartTour,
}: ProductJourneyPanelProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const hasProject = projectCount > 0;
  const hasSelection = Boolean(selectedProjectName);

  const steps = [
    {
      num: '1',
      title: isVi ? 'Tạo Project hoặc chạy Onboarding Wizard' : 'Create Project or Run Onboarding Wizard',
      detail: isVi
        ? 'Khởi tạo dự án mới (hoặc chọn mẫu CRM / HRM / Inventory) để có Business Definition ban đầu.'
        : 'Create a project (or pick CRM / HRM / Inventory) as your initial Business Definition.',
      done: hasProject,
      active: !hasProject,
      cta: isVi ? (hasProject ? 'Xem Projects' : 'Tạo project') : (hasProject ? 'Open Projects' : 'Create project'),
      target: 'projects' as StudioSection,
      enabled: canCreate || hasProject,
    },
    {
      num: '2',
      title: isVi ? 'Thiết kế Nghiệp vụ, Dữ liệu & Giao diện' : 'Design Business, Data & App UI',
      detail: isVi
        ? 'Khai báo Entity, Rule, Flow, và cấu hình Page/Form/Table/Theme trong Business Workbench & App Designer.'
        : 'Define Entities, Rules, Flows, and Pages/Forms/Tables/Theme in Business Workbench & App Designer.',
      done: hasSelection,
      active: hasProject && !hasSelection,
      cta: isVi ? 'Mở Workbench' : 'Open Workbench',
      target: 'workbench' as StudioSection,
      enabled: true,
    },
    {
      num: '3',
      title: isVi ? 'Lưu Revision & Sinh Ứng Dụng' : 'Save Revision & Generate App',
      detail: isVi
        ? 'Mở Sinh ứng dụng (Generation Explorer), chạy biên dịch Backend .NET 10, Frontend React & DB migrations.'
        : 'Open Generation Explorer to compile the .NET 10 Backend, React Frontend, and DB migrations.',
      done: Boolean(hasRevision || hasJob),
      active: hasSelection && !hasJob,
      cta: isVi ? 'Sinh ứng dụng' : 'Generate App',
      target: 'generation' as StudioSection,
      enabled: true,
    },
    {
      num: '4',
      title: isVi ? 'Tải ZIP & Chạy Độc Lập' : 'Download ZIP & Run Standalone',
      detail: isVi
        ? 'Tải gói ZIP mã nguồn sạch về máy, giải nén và chạy độc lập không cần BusinessForge Studio.'
        : 'Download the clean-room ZIP archive, extract it, and run your standalone app without Studio.',
      done: Boolean(hasRelease),
      active: Boolean(hasJob) && !hasRelease,
      cta: isVi ? 'Xem Phát hành' : 'View Releases',
      target: 'releases' as StudioSection,
      enabled: true,
    },
  ];

  return (
    <Panel
      heading={
        isVi
          ? 'Lộ trình tạo 1 sản phẩm hoàn chỉnh (4 bước)'
          : 'How to Build a Standalone Product (4 Steps)'
      }
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '12px', flexWrap: 'wrap', marginBottom: '12px' }}>
        <p className="muted" style={{ margin: 0 }}>
          {selectedProjectName
            ? (isVi ? `Project đang chọn: ${selectedProjectName}. Thực hiện lần lượt từ Bước 2 → Bước 4.` : `Selected project: ${selectedProjectName}. Continue from Step 2 → Step 4.`)
            : (isVi ? 'Bắt đầu từ Bước 1 để tạo project đầu tiên hoặc chọn 1 project trong danh sách bên dưới.' : 'Start at Step 1 to create your first project or pick one below.')}
        </p>
        <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
          <Button size="sm" variant="secondary" icon="book-open" label={isVi ? 'Hướng dẫn' : 'Guide'} onActivate={onOpenGuide} />
          <Button size="sm" variant="secondary" icon="play" label={isVi ? 'Tour tương tác' : 'Start Tour'} onActivate={onStartTour} />
        </div>
      </div>
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
          gap: '12px',
        }}
      >
        {steps.map(step => (
          <div
            key={step.num}
            style={{
              border: '1px solid var(--bf-color-border)',
              borderRadius: 'var(--bf-radius-md)',
              padding: '12px',
              display: 'flex',
              flexDirection: 'column',
              justifyContent: 'space-between',
              gap: '8px',
            }}
          >
            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '6px' }}>
                <Badge tone={step.done ? 'success' : step.active ? 'info' : 'neutral'}>
                  {isVi ? `Bước ${step.num}` : `Step ${step.num}`}
                </Badge>
                {step.done && <Icon name="folder" size={14} />}
              </div>
              <strong style={{ display: 'block', marginBottom: '4px' }}>{step.title}</strong>
              <p className="muted" style={{ margin: 0, fontSize: '0.85rem' }}>{step.detail}</p>
            </div>
            <div>
              <Button
                size="sm"
                variant={step.active ? 'primary' : 'secondary'}
                label={step.cta}
                disabled={!step.enabled}
                onActivate={() => {
                  if (step.num === '1' && canCreate && !hasProject && onCreateProject) {
                    onCreateProject();
                  } else {
                    onNavigate(step.target);
                  }
                }}
              />
            </div>
          </div>
        ))}
      </div>
    </Panel>
  );
}
