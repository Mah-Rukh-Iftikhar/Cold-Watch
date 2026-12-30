// Placeholder pages. Later branches replace these with the real screens.
const Page = ({ kicker, title, text, icon }) => <>
  <header className="hero"><div><small>{kicker}</small><h1>{title}</h1><p>{text}</p></div><span aria-hidden="true">{icon}</span></header>
  {/* TODO: replace this placeholder with the real screen */}
  <div className="empty">This screen is added in a later branch.</div>
</>;
export const Dashboard = () => <Page kicker="FACILITY OVERVIEW" title="Dashboard" text="Outdoor weather risks, rooms and stock at a glance." icon="🧊" />;
export const Alerts = () => <Page kicker="MONITORING" title="Live alerts" text="Review outdoor weather warnings and record your response." icon="⛈️" />;
export const Rooms = () => <Page kicker="FACILITY CONDITIONS" title="Rooms & requirements" text="Storage rooms and the limits each one is rated for." icon="🚪" />;
export const Stock = () => <Page kicker="INVENTORY" title="Products & stock" text="Track what is stored in each room." icon="📦" />;
export const Admin = () => <Page kicker="ADMINISTRATION" title="Admin" text="Manage alert rules and users." icon="⚙️" />;
