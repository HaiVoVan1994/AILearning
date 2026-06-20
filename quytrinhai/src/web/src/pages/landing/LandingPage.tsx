import { Link } from 'react-router-dom'

const modules = [
  {
    icon: '📄',
    name: 'Document Q&A',
    desc: 'Upload any document. Ask any question. Get an instant, cited answer.',
  },
  {
    icon: '📊',
    name: 'KPI Evaluation',
    desc: 'Upload employee KPI data. Get structured performance evaluations in seconds.',
  },
  {
    icon: '🧾',
    name: 'Invoice Billing',
    desc: 'Photograph an invoice. Extract all line items. Generate a billing PDF instantly.',
  },
  {
    icon: '👥',
    name: 'HR Screening',
    desc: 'Upload CVs and a job description. Get a ranked shortlist with reasoning.',
  },
]

const testimonials = [
  {
    quote: 'QuyTrinhAI cut our document review time from hours to minutes. Our operations team loves it.',
    name: 'Nguyen Thi Lan',
    title: 'Operations Manager',
    company: 'Viet Pacific Corp',
  },
  {
    quote: 'The KPI evaluation module replaced a full day of manual work. Remarkable accuracy.',
    name: 'Tran Van Duc',
    title: 'HR Director',
    company: 'Saigon Logistics',
  },
  {
    quote: 'Invoice extraction used to take our finance team 3 hours. Now it is done in 2 minutes.',
    name: 'Le Minh Khoa',
    title: 'CFO',
    company: 'Delta Trading',
  },
]

export default function LandingPage() {
  return (
    <div className="min-h-screen bg-white dark:bg-gray-950 text-gray-900 dark:text-gray-100">
      {/* Nav */}
      <nav className="sticky top-0 z-50 border-b border-gray-200 dark:border-gray-800 bg-white/80 dark:bg-gray-950/80 backdrop-blur-md">
        <div className="max-w-6xl mx-auto px-6 h-16 flex items-center justify-between">
          <span className="font-bold text-lg tracking-tight">QuyTrinhAI</span>
          <div className="hidden md:flex items-center gap-8 text-sm text-gray-600 dark:text-gray-400">
            <a href="#features" className="hover:text-gray-900 dark:hover:text-white">Features</a>
            <a href="#modules" className="hover:text-gray-900 dark:hover:text-white">Modules</a>
            <a href="#pricing" className="hover:text-gray-900 dark:hover:text-white">Pricing</a>
          </div>
          <Link
            to="/app/chat"
            className="bg-blue-600 text-white text-sm font-medium px-4 py-2 rounded-lg hover:bg-blue-700 transition-colors"
          >
            Try free
          </Link>
        </div>
      </nav>

      {/* Hero */}
      <section className="max-w-6xl mx-auto px-6 pt-24 pb-20 text-center">
        <div className="inline-block bg-blue-50 dark:bg-blue-950 text-blue-700 dark:text-blue-300 text-xs font-semibold px-3 py-1 rounded-full mb-6 uppercase tracking-wider">
          AI for enterprise workflows
        </div>
        <h1 className="text-5xl md:text-6xl font-extrabold tracking-tight leading-tight mb-6">
          Keep work moving.<br />
          <span className="text-blue-600">AI for every enterprise workflow.</span>
        </h1>
        <p className="text-xl text-gray-500 dark:text-gray-400 max-w-2xl mx-auto mb-10">
          QuyTrinhAI automates your repetitive workflows — document review, KPI evaluation,
          invoice processing, and HR screening — so your team focuses on what matters.
        </p>
        <div className="flex flex-col sm:flex-row gap-3 justify-center">
          <Link
            to="/app/chat"
            className="bg-blue-600 text-white font-semibold px-6 py-3 rounded-xl hover:bg-blue-700 transition-colors"
          >
            Get started free
          </Link>
          <a
            href="#modules"
            className="border border-gray-300 dark:border-gray-700 font-semibold px-6 py-3 rounded-xl hover:bg-gray-50 dark:hover:bg-gray-800 transition-colors"
          >
            See how it works →
          </a>
        </div>
        {/* Hero product preview */}
        <div className="mt-16 rounded-2xl border border-gray-200 dark:border-gray-700 bg-gray-50 dark:bg-gray-900 p-1 shadow-2xl">
          <div className="rounded-xl bg-white dark:bg-gray-800 p-6 text-left">
            <div className="flex items-center gap-2 mb-4">
              <div className="w-3 h-3 rounded-full bg-red-400" />
              <div className="w-3 h-3 rounded-full bg-yellow-400" />
              <div className="w-3 h-3 rounded-full bg-green-400" />
              <span className="ml-4 text-sm text-gray-400">QuyTrinhAI Chat</span>
            </div>
            <div className="space-y-3 text-sm">
              <div className="flex gap-3">
                <span className="text-gray-400 text-xs mt-0.5">You</span>
                <p className="bg-blue-50 dark:bg-blue-950 text-blue-900 dark:text-blue-100 rounded-lg px-3 py-2">
                  Summarize the Q3 performance report and flag any KPIs below target.
                </p>
              </div>
              <div className="flex gap-3">
                <span className="text-gray-400 text-xs mt-0.5">AI</span>
                <div className="bg-gray-100 dark:bg-gray-700 rounded-lg px-3 py-2 text-gray-800 dark:text-gray-200 max-w-lg">
                  <p>Based on the Q3 report, here are the key findings:</p>
                  <ul className="list-disc list-inside mt-1 space-y-1 text-xs">
                    <li>Revenue: 112% of target ✅</li>
                    <li>Customer satisfaction: 78% — <span className="text-red-500">below 85% target</span></li>
                    <li>Delivery time: 3.2 days avg — <span className="text-red-500">above 2.5 day target</span></li>
                  </ul>
                  <span className="inline-block w-1 h-4 bg-blue-500 animate-pulse ml-1" />
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Social proof */}
      <section className="border-y border-gray-100 dark:border-gray-800 py-10">
        <div className="max-w-6xl mx-auto px-6">
          <p className="text-center text-sm text-gray-400 mb-8 uppercase tracking-wider font-medium">
            Trusted by teams that ship
          </p>
          <div className="flex flex-wrap justify-center gap-12 text-center">
            <div><div className="text-3xl font-extrabold text-gray-900 dark:text-white">10×</div><div className="text-sm text-gray-500">Faster document review</div></div>
            <div><div className="text-3xl font-extrabold text-gray-900 dark:text-white">$340</div><div className="text-sm text-gray-500">Saved per employee/month</div></div>
            <div><div className="text-3xl font-extrabold text-gray-900 dark:text-white">4,080</div><div className="text-sm text-gray-500">Hours automated per year</div></div>
            <div><div className="text-3xl font-extrabold text-gray-900 dark:text-white">4</div><div className="text-sm text-gray-500">Workflow modules</div></div>
          </div>
        </div>
      </section>

      {/* Features — 3 columns */}
      <section id="features" className="max-w-6xl mx-auto px-6 py-24">
        <h2 className="text-3xl font-bold text-center mb-16">Keep work moving 24/7</h2>
        <div className="grid md:grid-cols-3 gap-8">
          {[
            { icon: '⚡', title: 'Keep work moving 24/7', desc: 'AI works while your team sleeps. Documents answered instantly, any time.' },
            { icon: '🤖', title: 'Ask your on-demand assistant', desc: 'One place for all workflows. No switching between tools.' },
            { icon: '🔗', title: 'Bring all your work together', desc: 'Upload, analyse, extract, generate — all in one platform.' },
          ].map((f) => (
            <div key={f.title} className="bg-gray-50 dark:bg-gray-900 rounded-2xl p-6 border border-gray-100 dark:border-gray-800">
              <div className="text-3xl mb-4">{f.icon}</div>
              <h3 className="font-bold text-lg mb-2">{f.title}</h3>
              <p className="text-gray-500 dark:text-gray-400 text-sm">{f.desc}</p>
            </div>
          ))}
        </div>
      </section>

      {/* Modules showcase */}
      <section id="modules" className="max-w-6xl mx-auto px-6 py-12 space-y-20">
        <h2 className="text-3xl font-bold text-center">Workflow modules</h2>
        {modules.map((m, i) => (
          <div
            key={m.name}
            className={`flex flex-col md:flex-row gap-12 items-center ${i % 2 === 1 ? 'md:flex-row-reverse' : ''}`}
          >
            <div className="flex-1">
              <div className="text-4xl mb-4">{m.icon}</div>
              <h3 className="text-2xl font-bold mb-3">{m.name}</h3>
              <p className="text-gray-500 dark:text-gray-400">{m.desc}</p>
              <Link to="/app/chat" className="inline-block mt-6 text-blue-600 font-medium hover:underline text-sm">
                Try it now →
              </Link>
            </div>
            <div className="flex-1 bg-gradient-to-br from-blue-50 to-indigo-100 dark:from-blue-950 dark:to-indigo-900 rounded-2xl h-52 flex items-center justify-center text-6xl">
              {m.icon}
            </div>
          </div>
        ))}
      </section>

      {/* Testimonials */}
      <section className="bg-gray-50 dark:bg-gray-900 py-24">
        <div className="max-w-6xl mx-auto px-6">
          <h2 className="text-3xl font-bold text-center mb-14">What our customers say</h2>
          <div className="grid md:grid-cols-3 gap-6">
            {testimonials.map((t) => (
              <div key={t.name} className="bg-white dark:bg-gray-800 rounded-2xl p-6 border border-gray-100 dark:border-gray-700 shadow-sm">
                <p className="text-gray-700 dark:text-gray-300 text-sm italic mb-6">"{t.quote}"</p>
                <div>
                  <div className="font-semibold text-sm">{t.name}</div>
                  <div className="text-xs text-gray-400">{t.title} · {t.company}</div>
                </div>
              </div>
            ))}
          </div>
        </div>
      </section>

      {/* Pricing teaser */}
      <section id="pricing" className="max-w-4xl mx-auto px-6 py-24">
        <h2 className="text-3xl font-bold text-center mb-4">Start free, scale when you're ready</h2>
        <p className="text-center text-gray-500 mb-12">No credit card required. Free forever for small teams.</p>
        <div className="grid md:grid-cols-2 gap-6">
          <div className="border border-gray-200 dark:border-gray-700 rounded-2xl p-8">
            <div className="font-bold text-xl mb-2">Free</div>
            <div className="text-3xl font-extrabold mb-4">$0<span className="text-sm font-normal text-gray-400">/month</span></div>
            <ul className="space-y-2 text-sm text-gray-600 dark:text-gray-400 mb-8">
              <li>✓ 100 AI queries/month</li>
              <li>✓ 2 workflow modules</li>
              <li>✓ 5 document uploads</li>
            </ul>
            <Link to="/app/chat" className="block text-center border border-blue-600 text-blue-600 font-medium py-2 rounded-lg hover:bg-blue-50 transition-colors">
              Get started
            </Link>
          </div>
          <div className="bg-blue-600 text-white rounded-2xl p-8">
            <div className="font-bold text-xl mb-2">Pro</div>
            <div className="text-3xl font-extrabold mb-4">$49<span className="text-sm font-normal opacity-70">/month</span></div>
            <ul className="space-y-2 text-sm opacity-90 mb-8">
              <li>✓ Unlimited AI queries</li>
              <li>✓ All 4+ workflow modules</li>
              <li>✓ Unlimited document uploads</li>
              <li>✓ Priority support</li>
            </ul>
            <Link to="/app/chat" className="block text-center bg-white text-blue-600 font-medium py-2 rounded-lg hover:bg-blue-50 transition-colors">
              Start 14-day trial
            </Link>
          </div>
        </div>
      </section>

      {/* Final CTA */}
      <section className="bg-blue-600 text-white py-20 text-center">
        <h2 className="text-4xl font-extrabold mb-4">Try for free.</h2>
        <p className="text-blue-200 mb-8">No credit card required. Free forever for small teams.</p>
        <div className="flex flex-col sm:flex-row gap-4 justify-center">
          <Link to="/app/chat" className="bg-white text-blue-600 font-semibold px-8 py-3 rounded-xl hover:bg-blue-50 transition-colors">
            Get started on QuyTrinhAI
          </Link>
          <a href="mailto:hello@quytrinha.com" className="border border-white text-white font-semibold px-8 py-3 rounded-xl hover:bg-blue-700 transition-colors">
            Request a demo
          </a>
        </div>
      </section>

      {/* Footer */}
      <footer className="border-t border-gray-200 dark:border-gray-800 py-10">
        <div className="max-w-6xl mx-auto px-6 flex flex-col md:flex-row justify-between items-center gap-4 text-sm text-gray-400">
          <div>
            <span className="font-bold text-gray-700 dark:text-gray-300">QuyTrinhAI</span>
            <span className="ml-3">Keep work moving — AI for every enterprise workflow.</span>
          </div>
          <div className="flex gap-6">
            <a href="#features" className="hover:text-gray-600">Features</a>
            <a href="#modules" className="hover:text-gray-600">Modules</a>
            <a href="#pricing" className="hover:text-gray-600">Pricing</a>
            <a href="mailto:hello@quytrinha.com" className="hover:text-gray-600">Contact</a>
          </div>
          <div>© 2025 QuyTrinhAI</div>
        </div>
      </footer>
    </div>
  )
}
