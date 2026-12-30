import { Link } from "react-router-dom";
import { InstallButton } from "../components/InstallApp";
import { LangSwitch } from "../components/layout/LangSwitch";
import { LegalLinks } from "../components/layout/Shells";
import { Icon } from "../components/ui/Icon";
import { tr } from "../i18n";

export function WelcomePage() {
  return (
    <div className="welcome">
      <div className="welcome__lang"><LangSwitch /></div>
      <main className="welcome__main">
        <span className="welcome__logo"><Icon name="check" size={52} /></span>
        <h1>NeverMind</h1>
        <p>{tr("Przypomnienia, płatności, zadania i więcej – w jednym miejscu.", "Reminders, payments, tasks and more – in one place.")}</p>
      </main>
      <Link to="/logowanie" className="btn btn--primary welcome__start"><span>{tr("Zaczynamy", "Get started")}</span><Icon name="arrow" /></Link>
      <div className="welcome__install"><InstallButton variant="ghost" /></div>
      <LegalLinks />
    </div>
  );
}
