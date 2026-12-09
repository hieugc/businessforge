type StatusMessageProps = {
  kind:'status'|'error'|'success';
  message:string;
};

// Use a live status for updates and an alert only when action failed.
export function StatusMessage({kind,message}:StatusMessageProps) {
  if(!message)return null;
  if(kind==='error')return <p role="alert" className="error">{message}</p>;
  if(kind==='success')return <p role="status" className="success-note">{message}</p>;
  return <p role="status">{message}</p>;
}
