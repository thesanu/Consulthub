export default function Loading() {
  return (
    <main className="mx-auto max-w-5xl space-y-4 px-5 py-10" aria-busy="true" aria-label="Loading">
      <div className="skeleton h-9 w-1/3" /><div className="skeleton h-4 w-2/3" />
      <div className="grid gap-4 md:grid-cols-3"><div className="skeleton h-40" /><div className="skeleton h-40" /><div className="skeleton h-40" /></div>
    </main>
  );
}
