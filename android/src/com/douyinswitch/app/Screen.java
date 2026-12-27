package com.douyinswitch.app;

import android.app.*;
import android.content.*;
import android.content.res.ColorStateList;
import android.graphics.*;
import android.graphics.drawable.*;
import android.view.*;
import android.widget.*;
import android.text.*;

abstract class Screen extends Activity {
    static final int BG=0xff0e0f14,CARD=0xff1c1d25,FIELD=0xff12131a,WHITE=0xfff8f8fc,
        DIM=0xffa8aab9,RED=0xfff02e55,PINK=0xffff597a,CYAN=0xff64e5da,SOFT=0xff30202c,LINE=0xff30323f;
    int dp(int v){return Math.round(getResources().getDisplayMetrics().density*v);}
    LinearLayout.LayoutParams lp(int w,int h,int top){
        LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(w,h);p.topMargin=dp(top);return p;
    }
    GradientDrawable bg(int color,int r){
        GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(r));return d;
    }
    LinearLayout col(){
        LinearLayout x=new LinearLayout(this);x.setOrientation(LinearLayout.VERTICAL);return x;
    }
    LinearLayout row(LinearLayout parent,int top){
        LinearLayout x=new LinearLayout(this);x.setGravity(Gravity.CENTER_VERTICAL);parent.addView(x,lp(-1,-2,top));return x;
    }
    void grow(View v){
        LinearLayout.LayoutParams p=(LinearLayout.LayoutParams)v.getLayoutParams();p.width=0;p.weight=1;v.setLayoutParams(p);
    }
    LinearLayout card(LinearLayout p){
        LinearLayout b=col();b.setBackground(bg(CARD,18));b.setPadding(dp(17),dp(17),dp(17),dp(17));p.addView(b,lp(-1,-2,14));return b;
    }
    TextView txt(LinearLayout p,String s,int size,int color,boolean bold,int top){
        TextView t=new TextView(this);t.setText(s);t.setTextSize(size);t.setTextColor(color);t.setIncludeFontPadding(false);
        if(bold)t.setTypeface(Typeface.DEFAULT_BOLD);
        p.addView(t,lp(-2,-2,top));return t;
    }
    void title(LinearLayout p,String s){txt(p,s,19,WHITE,true,0);}
    TextView sub(LinearLayout p,String s){return txt(p,s,13,DIM,false,7);}
    TextView action(LinearLayout p,String s,View.OnClickListener click){
        TextView t=txt(p,s,14,PINK,true,0);t.setPadding(dp(6),0,dp(2),0);t.setMinHeight(dp(42));t.setGravity(Gravity.CENTER);
        t.setOnClickListener(click);return t;
    }
    TextView btn(LinearLayout p,String text,boolean primary,View.OnClickListener click){
        boolean horizontal=p.getOrientation()==LinearLayout.HORIZONTAL;
        TextView t=new TextView(this);t.setGravity(Gravity.CENTER);t.setTypeface(Typeface.DEFAULT_BOLD);
        t.setTextSize(14);t.setText(text);t.setTextColor(WHITE);t.setMinHeight(dp(46));t.setPadding(dp(6),dp(8),dp(6),dp(8));
        t.setBackground(new RippleDrawable(ColorStateList.valueOf(0x33ffffff),bg(primary?RED:LINE,12),null));
        LinearLayout.LayoutParams a=lp(horizontal?0:-1,-2,horizontal?0:14);
        if(horizontal){a.weight=1;if(p.getChildCount()>0)a.leftMargin=dp(9);}
        p.addView(t,a);t.setOnClickListener(click);return t;
    }
    EditText field(LinearLayout p,String label,String hint,String value,int lines){
        TextView cap=txt(p,label,13,DIM,true,13);
        EditText e=new EditText(this);e.setId(View.generateViewId());cap.setLabelFor(e.getId());
        e.setSingleLine(lines==1);e.setMinLines(lines);e.setTextSize(15);e.setTextColor(WHITE);e.setHint(hint);e.setHintTextColor(0xff808391);
        e.setText(value);e.setBackground(bg(FIELD,11));e.setPadding(dp(13),dp(12),dp(13),dp(12));
        if(lines>1)e.setGravity(Gravity.TOP|Gravity.START);
        e.setMinHeight(dp(48));p.addView(e,lp(-1,-2,7));return e;
    }
    String val(EditText e){return e.getText().toString().trim();}
    void watch(EditText e,java.util.function.Consumer<String> changed){
        e.addTextChangedListener(new TextWatcher(){
            public void afterTextChanged(Editable t){changed.accept(t.toString());}
            public void beforeTextChanged(CharSequence s,int i,int n,int a){}
            public void onTextChanged(CharSequence s,int i,int n,int a){}
        });
    }
    void toast(String s){Toast.makeText(this,s,Toast.LENGTH_SHORT).show();}
    void confirm(String title,String message,String ok,Runnable act){
        AlertDialog d=new AlertDialog.Builder(this).setTitle(title).setMessage(message).setNegativeButton("取消",null)
            .setPositiveButton(ok,(a,b)->act.run()).create();d.show();style(d);
    }
    void style(AlertDialog d){
        d.getWindow().setBackgroundDrawable(bg(CARD,20));
        for(int i=-3;i<0;i++)if(d.getButton(i)!=null)d.getButton(i).setTextColor(i==-1?PINK:DIM);
    }
    AlertDialog sheet(String title,LinearLayout content){
        ScrollView wrap=new ScrollView(this);
        content.setPadding(dp(22),dp(8),dp(22),dp(20));wrap.addView(content);
        AlertDialog d=new AlertDialog.Builder(this).setTitle(title).setView(wrap).setNegativeButton("关闭",null).show();
        style(d);return d;
    }
    class Icon extends View {
        final int type,color;
        Icon(int t,int c){super(Screen.this);type=t;color=c;}
        protected void onDraw(Canvas c){
            float k=Math.min(getWidth(),getHeight())/24f;
            c.translate((getWidth()-24*k)/2,(getHeight()-24*k)/2);c.scale(k,k);
            Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);p.setColor(color);p.setStyle(Paint.Style.STROKE);
            p.setStrokeWidth(1.9f);p.setStrokeCap(Paint.Cap.ROUND);p.setStrokeJoin(Paint.Join.ROUND);
            Path f=new Path();
            switch(type){
                case 0:f.moveTo(3,10);f.lineTo(12,3);f.lineTo(21,10);f.lineTo(21,21);f.lineTo(15,21);f.lineTo(15,14);f.lineTo(9,14);f.lineTo(9,21);f.lineTo(3,21);f.close();break;
                case 1:c.drawCircle(12,7,4,p);f.moveTo(4,21);f.cubicTo(4,11,20,11,20,21);break;
                case 2:
                    f.moveTo(11,2);f.cubicTo(12,7,5,9,5,15);f.cubicTo(5,24,20,24,20,14);f.quadTo(20,11,17,8);f.quadTo(17,11,15,12);f.quadTo(16,6,11,2);f.close();break;
                case 3:c.drawRoundRect(2,4,22,20,4,4,p);f.moveTo(10,9);f.lineTo(15,12);f.lineTo(10,15);f.close();break;
                case 4:c.drawCircle(12,12,3.5f,p);for(int i=0;i<12;i++){double a=i*Math.PI/6;float r=i%2==0?10:8.4f;float x=12+r*(float)Math.cos(a),y=12+r*(float)Math.sin(a);if(i==0)f.moveTo(x,y);else f.lineTo(x,y);}f.close();break;
                default:
                    p.setStyle(Paint.Style.FILL);
                    f.moveTo(10,1);f.cubicTo(11,7,3,9,3,15);f.cubicTo(3,26,21,25,21,14);f.quadTo(21,10,17,7);f.quadTo(18,11,15,12);f.quadTo(16,5,10,1);
                    p.setShader(new LinearGradient(8,0,17,23,0xffff886c,RED,Shader.TileMode.CLAMP));c.drawPath(f,p);p.setShader(null);
                    p.setColor(0xffffd6ac);f.reset();f.moveTo(12,13);f.cubicTo(13,16,17,17,14,21);f.cubicTo(9,23,7,18,12,13);f.close();
            }
            c.drawPath(f,p);
        }
    }
    void nav(LinearLayout root,int page,java.util.function.IntConsumer go){
        LinearLayout strip=row(root,0);strip.setBackgroundColor(0xff16171e);
        String[] names={"工作台","账号","续火花","作品","设置"};
        for(int i=0;i<names.length;i++){
            int n=i,color=page==i?PINK:DIM;
            LinearLayout b=col();b.setGravity(Gravity.CENTER);b.setOnClickListener(v->go.accept(n));
            b.addView(new Icon(i,color),lp(dp(25),dp(25),0));txt(b,names[i],11,color,page==i,4);
            strip.addView(b,new LinearLayout.LayoutParams(0,dp(67),1));
        }
    }
}
