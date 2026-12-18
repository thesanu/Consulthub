export default function Loading() {
  return (
    <div className="space-y-4" aria-busy="true" aria-label="Loading">
      <div className="skeleton h-9 w-1/3" /><div className="skeleton h-4 w-1/2" />
      <div className="grid gap-4 md:grid-cols-3"><div className="skeleton h-36" /><div className="skeleton h-36" /><div className="skeleton h-36" /></div>
    </div>
  );
}
