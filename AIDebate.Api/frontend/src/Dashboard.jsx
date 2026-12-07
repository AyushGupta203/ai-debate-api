import { useState } from 'react';
import ReactMarkdown from 'react-markdown';
import './Dashboard.css';

// Expected debate turns (used for skeleton loading)
const EXPECTED_TURNS = [
  { side: 'pro', phase: 'opening', label: 'PRO Opening' },
  { side: 'con', phase: 'opening', label: 'CON Opening' },
  { side: 'pro', phase: 'rebuttal', label: 'PRO Rebuttal' },
  { side: 'con', phase: 'rebuttal', label: 'CON Rebuttal' },
  { side: 'critic', phase: 'critique', label: 'Critic Analysis' },
];

const markdownComponents = {
  a: ({ href, children }) => {
    const isSafeUrl = /^https?:\/\//i.test(href || '');
    if (!isSafeUrl) return <span>{children}</span>;
    return (
      <a href={href} target="_blank" rel="noopener noreferrer">
        {children}
      </a>
    );
  }
};

function Dashboard({ token, onLogout }) {
  const [question, setQuestion] = useState('');
  const [result, setResult] = useState(null);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');

 const startDebate = async () => {
  if (question.trim().length < 10) {
    setError('Question must be at least 10 characters long');
    return;
  }
  if (question.trim().length > 200) {
    setError('Question must not exceed 200 characters');
    return;
  }

  setIsLoading(true);
  setError('');
  setResult(null);

  try {
    const response = await fetch('https://d164q8ldfp3d0m.cloudfront.net/api/Debate', {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        'Authorization': `Bearer ${token}`
      },
      body: JSON.stringify({ question })
    });

    if (!response.ok) {
      // 401 — session expired
      if (response.status === 401) {
        throw new Error('Session expired. Please logout and login again.');
      }

      // 429 — rate limit hit
      if (response.status === 429) {
        let retryMsg = 'Daily limit reached. Please try again tomorrow.';
        try {
          const errData = await response.json();
          if (errData.error) retryMsg = errData.error;
          if (errData.retryAfterSeconds) {
            const hours = Math.round(errData.retryAfterSeconds / 3600);
            retryMsg += ` (${hours} hours)`;
          }
        } catch (_) {}
        throw new Error(retryMsg);
      }

      // other errors
      let errMsg = 'Failed to start debate';
      try {
        const errData = await response.json();
        errMsg = errData.error || errMsg;
      } catch (_) {}
      throw new Error(errMsg);
    }

    const { id } = await response.json();
    pollDebate(id);
  } catch (err) {
    setError(err.message);
    setIsLoading(false);
  }
};

  // Polls debate status every 1.5 seconds until complete or failed
  const pollDebate = (debateId) => {
    const poll = async () => {
      try {
        const res = await fetch(`https://d164q8ldfp3d0m.cloudfront.net/api/Debate/${debateId}`, {
          headers: { 'Authorization': `Bearer ${token}` }
        });

        if (!res.ok) {
          setError('Failed to fetch debate progress');
          setIsLoading(false);
          return;
        }

        const data = await res.json();
        setResult(data);

        if (data.status === 'completed') {
          setIsLoading(false);
          return;
        }
        if (data.status === 'failed') {
          setError('Debate failed. Please try again.');
          setIsLoading(false);
          return;
        }
      } catch (e) {
        // network error — keep polling
      }
      setTimeout(poll, 1500);
    };
    poll();
  };

  return (
    <div className="dashboard-container">

      <header className="dashboard-header">
        <h1>⚖️ AI Debate Arena</h1>
        <button className="logout-btn" onClick={onLogout}>Logout</button>
      </header>

      <main className="dashboard-content">

        <div className="input-section">
          <input
            type="text"
            className="debate-input"
            placeholder="Enter your question here..."
            value={question}
            onChange={(e) => setQuestion(e.target.value)}
            disabled={isLoading}
            maxLength={200}
          />
          <button className="start-btn" onClick={startDebate} disabled={isLoading}>
            {isLoading ? 'Generating Debate...' : 'Start Debate'}
          </button>
        </div>

        {error && <div className="error-message">{error}</div>}

        {/* Show cards as turns arrive; skeleton placeholders while loading */}
        {(result || isLoading) && (
          <div className="results-container">

            <div className="question-display">
              <h3>Your Question:</h3>
              <p>{result?.question || question}</p>
            </div>

            <div className="turns-grid">
              {EXPECTED_TURNS.map((expected, idx) => {
                const turn = result?.turns?.find(
                  t => t.side === expected.side && t.phase === expected.phase
                );

                if (turn) {
                  return (
                    <div key={idx} className={`card ${String(turn.side).toLowerCase()}-card`}>
                      <div className="card-header">
                        <h4>{turn.side?.toUpperCase()}</h4>
                        <span className="phase-badge">{turn.phase}</span>
                      </div>
                      <div className="card-body">
                        <div className="content-text">
                          <ReactMarkdown components={markdownComponents}>
                            {turn.content || ''}
                          </ReactMarkdown>
                        </div>
                        <div className="summary-box">
                          <strong>In Short:</strong>
                          <ReactMarkdown components={markdownComponents}>
                            {turn.summary || ''}
                          </ReactMarkdown>
                        </div>
                      </div>
                    </div>
                  );
                }

                // skeleton card
                return (
                  <div key={idx} className={`card ${expected.side}-card skeleton-card`}>
                    <div className="card-header">
                      <h4>{expected.label}</h4>
                      <span className="phase-badge">generating...</span>
                    </div>
                    <div className="card-body">
                      <div className="skeleton-line" style={{ width: '90%' }}></div>
                      <div className="skeleton-line" style={{ width: '75%' }}></div>
                      <div className="skeleton-line" style={{ width: '85%' }}></div>
                    </div>
                  </div>
                );
              })}
            </div>

            {/* Verdict */}
            {result?.verdict ? (
              <div className="card advisor-card">
                <div className="card-header">
                  <h4>Expert Advisor Verdict</h4>
                  <span className="confidence-badge">
                    Confidence: {result.verdict.confidence}/10
                  </span>
                </div>
                <div className="card-body">
                  <h3 className="outcome-text">{result.verdict.outcome}</h3>
                  <div className="verdict-summary">
                    <ReactMarkdown components={markdownComponents}>
                      {result.verdict.summary || ''}
                    </ReactMarkdown>
                  </div>
                </div>
              </div>
            ) : (
              <div className="card advisor-card skeleton-card">
                <div className="card-header">
                  <h4>Expert Advisor Verdict</h4>
                  <span className="phase-badge">waiting...</span>
                </div>
                <div className="card-body">
                  <div className="skeleton-line" style={{ width: '40%', height: '20px' }}></div>
                  <div className="skeleton-line" style={{ width: '85%' }}></div>
                  <div className="skeleton-line" style={{ width: '70%' }}></div>
                </div>
              </div>
            )}

          </div>
        )}

      </main>
    </div>
  );
}

export default Dashboard;