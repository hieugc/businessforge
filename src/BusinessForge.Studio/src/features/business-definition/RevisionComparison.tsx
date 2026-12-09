import type {ProjectManifest} from '../../shared/api/session-api';

const PREVIEW_CHARACTERS = 12000;
function preview(value:string) {
  // Comparison is a preview; the full original draft remains in JSON source.
  return value.length>PREVIEW_CHARACTERS?value.slice(0,PREVIEW_CHARACTERS)+'\n…':value;
}
function pretty(value:string) {
  try {return JSON.stringify(JSON.parse(value),null,2);}
  catch {return value;}
}

export function RevisionComparison({draft,loading,remote}:{
  draft:string;loading:boolean;remote:ProjectManifest|null;
}) {
  return <section className="panel designer-panel" aria-label="Đối chiếu revision">
    <h2>Đối chiếu revision</h2>
    <p>Draft của bạn chưa bị thay đổi. Có thể sao chép bản đầy đủ trong JSON source trước khi tải lại.</p>
    {loading?<p role="status">Đang tải revision mới nhất…</p>:!remote?
      <p>Không tải được revision mới nhất.</p>:
      <details>
        <summary>Xem draft và revision trên máy chủ</summary>
        <div className="form-two">
          <label>Draft của bạn<textarea className="json-editor" readOnly value={preview(draft)} /></label>
          <label>Revision máy chủ<textarea className="json-editor" readOnly value={preview(pretty(remote.canonicalSnapshot))} /></label>
        </div>
      </details>}
  </section>;
}
